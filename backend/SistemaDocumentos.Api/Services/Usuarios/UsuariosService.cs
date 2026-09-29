using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Data.Configurations;
using SistemaDocumentos.Api.Models;
using SistemaDocumentos.Api.Models.Firmantes;
using SistemaDocumentos.Api.Security;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Usuarios;

public sealed class UsuariosService(ApplicationDbContext db, UserManager<ApplicationUser> manager,
    AccountWriteLock writes, IDataProtectionProvider protection, IHttpContextAccessor http)
{
    public static readonly string[] Roles = [DocumentAuthorization.Administrador, DocumentAuthorization.Disenador, DocumentAuthorization.Emisor, DocumentAuthorization.Consulta];
    private readonly IDataProtector protector = protection.CreateProtector("SistemaDocumentos.Usuarios.Version.v1");
    public async Task<PaginaDto<UsuarioAdministrativoDto>> ListAsync(string? buscar, string? rol, bool? activo, int pagina, int tamano, CancellationToken ct)
    {
        if (pagina < 1 || pagina > 100000 || tamano is not (25 or 50 or 100) || buscar?.Length > 120) throw PlantillasApiException.BadRequest("Paginación o búsqueda inválida.");
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(buscar)) query = query.Where(x => x.Email != null && x.Email.Contains(buscar.Trim()));
        if (activo.HasValue) query = query.Where(x => x.Activo == activo);
        if (!string.IsNullOrWhiteSpace(rol)) { ValidateRole(rol); query = query.Where(x => db.UserRoles.Any(ur => ur.UserId == x.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == rol))); }
        var count = await query.CountAsync(ct); var users = await query.OrderBy(x => x.Email).ThenBy(x => x.Id).Skip((pagina - 1) * tamano).Take(tamano).ToListAsync(ct);
        var rows = new List<UsuarioAdministrativoDto>(); foreach (var user in users) rows.Add(await MapAsync(user));
        return new(rows, count, pagina, tamano);
    }
    public async Task<UsuarioAdministrativoDto> GetAsync(string id, CancellationToken ct) => await MapAsync(await FindAsync(id, ct));
    private async Task<ApplicationUser> FindAsync(string id, CancellationToken ct) => await db.Users.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw PlantillasApiException.NotFound("La cuenta no existe.");
    private async Task<UsuarioAdministrativoDto> MapAsync(ApplicationUser u) => new(u.Id, u.Email ?? u.UserName ?? "Cuenta técnica",
        (await manager.GetRolesAsync(u)).ToArray(), u.Activo, u.DebeCambiarPassword, u.CreadoEnUtc, u.UltimoAccesoUtc,
        u.LockoutEnd > DateTimeOffset.UtcNow ? u.LockoutEnd : null, u.Id == PlantillasSeed.IntegrationUserId,
        protector.Protect(u.Id + "|" + u.ConcurrencyStamp));
    private static void ValidateRole(string role) { if (!Roles.Contains(role)) throw PlantillasApiException.BadRequest("Rol no permitido."); }
    internal static void Check(IdentityResult result)
    {
        if (result.Succeeded) return;
        if (result.Errors.Any(x => x.Code is "ConcurrencyFailure" or "DuplicateUserName" or "DuplicateEmail")) throw PlantillasApiException.Conflict("La cuenta cambió o el correo ya está registrado. Recarga antes de continuar.");
        // No devolver mensajes que puedan contener datos enviados ni contraseñas.
        throw PlantillasApiException.BadRequest("No se pudo completar el cambio. Revisa los datos; la contraseña requiere 12 caracteres, mayúscula, minúscula, número y símbolo.");
    }
    private async Task<string> AdministratorAsync(CancellationToken ct)
    {
        var principal = http.HttpContext!.User;
        var actor = await FindAsync(principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? "", ct);
        if (!actor.Activo || actor.DebeCambiarPassword || actor.SecurityStamp != principal.FindFirstValue("AspNet.Identity.SecurityStamp") || !await manager.IsInRoleAsync(actor, DocumentAuthorization.Administrador))
            throw PlantillasApiException.Unauthorized("Inicia sesión nuevamente.");
        return actor.Id;
    }
    private void Version(ApplicationUser u, string version)
    {
        if (u.Id == PlantillasSeed.IntegrationUserId) throw PlantillasApiException.Conflict("La cuenta técnica histórica no admite administración de acceso.");
        string value; try { value = protector.Unprotect(version); } catch (CryptographicException) { throw PlantillasApiException.Conflict("Versión inválida; recarga la cuenta."); }
        if (value != u.Id + "|" + u.ConcurrencyStamp) throw PlantillasApiException.Conflict("La cuenta cambió. Recarga sus datos antes de guardar.");
    }
    private static void Confirm(bool confirmed) { if (!confirmed) throw PlantillasApiException.BadRequest("Confirma explícitamente la operación."); }
    private async Task ProtectLastAsync(ApplicationUser user, bool removesAdmin, CancellationToken ct)
    {
        if (!removesAdmin || !user.Activo || !await manager.IsInRoleAsync(user, DocumentAuthorization.Administrador)) return;
        var admins = await (from u in db.Users
                            join ur in db.UserRoles on u.Id equals ur.UserId
                            join r in db.Roles on ur.RoleId equals r.Id
                            where u.Activo && r.Name == DocumentAuthorization.Administrador
                            select u.Id).Distinct().CountAsync(ct);
        if (admins <= 1) throw PlantillasApiException.Conflict("No puedes desactivar ni quitar el rol al último Administrador activo.");
    }
    internal void Audit(string? actor, string action, string? target, string result = "Correcto", string? detail = null) => db.Bitacoras.Add(new Bitacora
    {
        UsuarioId = actor,
        Entidad = action.StartsWith("Login") || action == "Logout" ? "Autenticacion" : "Usuario",
        EntidadId = target,
        Accion = action,
        Resultado = result,
        Detalle = detail,
        CreadoEn = DateTime.UtcNow,
        IP = http.HttpContext?.Connection.RemoteIpAddress?.ToString()
    });
    private static string Temporary()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!@#$%&*+-_";
        var chars = ("Aa9!" + string.Concat(Enumerable.Range(0, 20).Select(_ => alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)]))).ToCharArray();
        for (var i = chars.Length - 1; i > 0; i--) { var j = RandomNumberGenerator.GetInt32(i + 1); (chars[i], chars[j]) = (chars[j], chars[i]); }
        return new string(chars);
    }
    public Task<AccesoTemporalDto> CreateAsync(CrearUsuarioRequest r, CancellationToken ct) => writes.RunAsync(async () =>
    {
        var actor = await AdministratorAsync(ct); ValidateRole(r.Rol);
        var email = r.Email.Trim(); if (await manager.FindByEmailAsync(email) != null) throw PlantillasApiException.Conflict("El correo ya está registrado.");
        var password = Temporary(); var user = new ApplicationUser { Email = email, UserName = email, EmailConfirmed = false, Activo = r.Activo, DebeCambiarPassword = true, CreadoEnUtc = DateTime.UtcNow };
        Check(await manager.CreateAsync(user, password)); Check(await manager.AddToRoleAsync(user, r.Rol));
        Audit(actor, "UsuarioCreado", user.Id, detail: "Cuenta creada con cambio obligatorio y rol " + r.Rol);
        return new AccesoTemporalDto(await MapAsync(user), password);
    }, ct);
    public Task<UsuarioAdministrativoDto> StateAsync(string id, UsuarioEstadoRequest r, CancellationToken ct) => writes.RunAsync(async () =>
    {
        var actor = await AdministratorAsync(ct); Confirm(r.Confirmado); var user = await FindAsync(id, ct); Version(user, r.Version);
        await ProtectLastAsync(user, !r.Activo, ct); user.Activo = r.Activo; Check(await manager.UpdateSecurityStampAsync(user));
        Audit(actor, r.Activo ? "UsuarioActivado" : "UsuarioDesactivado", id); return await MapAsync(user);
    }, ct);
    public Task<UsuarioAdministrativoDto> RoleAsync(string id, UsuarioRolRequest r, CancellationToken ct) => writes.RunAsync(async () =>
    {
        var actor = await AdministratorAsync(ct); Confirm(r.Confirmado); ValidateRole(r.Rol); var user = await FindAsync(id, ct); Version(user, r.Version);
        await ProtectLastAsync(user, r.Rol != DocumentAuthorization.Administrador, ct);
        var old = await manager.GetRolesAsync(user); Check(await manager.RemoveFromRolesAsync(user, old)); Check(await manager.AddToRoleAsync(user, r.Rol)); Check(await manager.UpdateSecurityStampAsync(user));
        Audit(actor, "UsuarioRolCambiado", id, detail: "Rol anterior: " + string.Join(", ", old) + "; nuevo: " + r.Rol); return await MapAsync(user);
    }, ct);
    public Task<AccesoTemporalDto> ResetAsync(string id, RestablecerUsuarioRequest r, CancellationToken ct) => writes.RunAsync(async () =>
    {
        var actor = await AdministratorAsync(ct); Confirm(r.Confirmado); if (actor == id) throw PlantillasApiException.Conflict("Para tu propia cuenta utiliza Cambiar contraseña.");
        var user = await FindAsync(id, ct); Version(user, r.Version); var password = Temporary(); var token = await manager.GeneratePasswordResetTokenAsync(user);
        Check(await manager.ResetPasswordAsync(user, token, password)); user.DebeCambiarPassword = true;
        Check(await manager.SetLockoutEndDateAsync(user, null)); Check(await manager.ResetAccessFailedCountAsync(user)); Check(await manager.UpdateSecurityStampAsync(user));
        Audit(actor, "UsuarioAccesoRestablecido", id); return new AccesoTemporalDto(await MapAsync(user), password);
    }, ct);
}
