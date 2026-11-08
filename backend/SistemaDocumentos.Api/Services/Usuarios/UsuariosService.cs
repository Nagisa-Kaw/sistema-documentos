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
        if (pagina < 1 || pagina > 100000 || tamano is not (25 or 50 or 100) || buscar?.Length > 120) throw PlantillasApiException.BadRequest("PaginaciÃ³n o bÃºsqueda invÃ¡lida.");
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(buscar)) query = query.Where(x => x.Email != null && x.Email.Contains(buscar.Trim()));
        if (activo.HasValue) query = query.Where(x => x.Activo == activo);
        if (!string.IsNullOrWhiteSpace(rol)) { ValidateRole(rol); query = query.Where(x => db.UserRoles.Any(ur => ur.UserId == x.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == rol))); }
        var count = await query.CountAsync(ct); var users = await query.OrderBy(x => x.Email).ThenBy(x => x.Id).Skip((pagina - 1) * tamano).Take(tamano).ToListAsync(ct);
        var rows = new List<UsuarioAdministrativoDto>(); foreach (var user in users) rows.Add(await MapAsync(user));
        return new(rows, count, pagina, tamano);
    }
    public async Task<IReadOnlyList<UsuarioInstitucionOpcionDto>> InstitutionOptionsAsync(CancellationToken ct) =>
        await db.Instituciones.AsNoTracking().OrderBy(x=>x.Id).Select(x=>new UsuarioInstitucionOpcionDto(x.Id,
            x.Versiones.OrderByDescending(v=>v.Numero).Select(v=>v.Nombre).FirstOrDefault() ?? "Institución sin versión",x.Activa)).ToListAsync(ct);
    public async Task<UsuarioAdministrativoDto> GetAsync(string id, CancellationToken ct) => await MapAsync(await FindAsync(id, ct));
    private async Task<ApplicationUser> FindAsync(string id, CancellationToken ct) => await db.Users.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw PlantillasApiException.NotFound("La cuenta no existe.");
    private async Task<UsuarioAdministrativoDto> MapAsync(ApplicationUser u) => new(u.Id, u.Email ?? u.UserName ?? "Cuenta tÃ©cnica",
        (await manager.GetRolesAsync(u)).ToArray(), u.Activo, u.DebeCambiarPassword, u.CreadoEnUtc, u.UltimoAccesoUtc,
        u.LockoutEnd > DateTimeOffset.UtcNow ? u.LockoutEnd : null, u.Id == PlantillasSeed.IntegrationUserId,
        protector.Protect(u.Id + "|" + u.ConcurrencyStamp), u.InstitucionId, u.AccesoGlobalInstitucional);
    private static void ValidateRole(string role) { if (!Roles.Contains(role)) throw PlantillasApiException.BadRequest("Rol no permitido."); }
    internal static void Check(IdentityResult result)
    {
        if (result.Succeeded) return;
        if (result.Errors.Any(x => x.Code is "ConcurrencyFailure" or "DuplicateUserName" or "DuplicateEmail")) throw PlantillasApiException.Conflict("La cuenta cambiÃ³ o el correo ya estÃ¡ registrado. Recarga antes de continuar.");
        // No devolver mensajes que puedan contener datos enviados ni contraseÃ±as.
        throw PlantillasApiException.BadRequest("No se pudo completar el cambio. Revisa los datos; la contraseÃ±a requiere 12 caracteres, mayÃºscula, minÃºscula, nÃºmero y sÃ­mbolo.");
    }
    private async Task<string> AdministratorAsync(CancellationToken ct)
    {
        var principal = http.HttpContext!.User;
        var actor = await FindAsync(principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? "", ct);
        if (!actor.AccesoGlobalInstitucional || !actor.Activo || actor.DebeCambiarPassword || actor.SecurityStamp != principal.FindFirstValue("AspNet.Identity.SecurityStamp") || !await manager.IsInRoleAsync(actor, DocumentAuthorization.Administrador))
            throw PlantillasApiException.Unauthorized("Inicia sesiÃ³n nuevamente.");
        return actor.Id;
    }
    private void Version(ApplicationUser u, string version)
    {
        if (u.Id == PlantillasSeed.IntegrationUserId) throw PlantillasApiException.Conflict("La cuenta tÃ©cnica histÃ³rica no admite administraciÃ³n de acceso.");
        string value; try { value = protector.Unprotect(version); } catch (CryptographicException) { throw PlantillasApiException.Conflict("VersiÃ³n invÃ¡lida; recarga la cuenta."); }
        if (value != u.Id + "|" + u.ConcurrencyStamp) throw PlantillasApiException.Conflict("La cuenta cambiÃ³. Recarga sus datos antes de guardar.");
    }
    private static void Confirm(bool confirmed) { if (!confirmed) throw PlantillasApiException.BadRequest("Confirma explÃ­citamente la operaciÃ³n."); }
    private async Task ProtectLastAsync(ApplicationUser user, bool removesAdmin, CancellationToken ct)
    {
        if (!removesAdmin || !user.Activo || !user.AccesoGlobalInstitucional || !await manager.IsInRoleAsync(user, DocumentAuthorization.Administrador)) return;
        var admins = await (from u in db.Users
                            join ur in db.UserRoles on u.Id equals ur.UserId
                            join r in db.Roles on ur.RoleId equals r.Id
                            where u.Activo && u.AccesoGlobalInstitucional && r.Name == DocumentAuthorization.Administrador
                            select u.Id).Distinct().CountAsync(ct);
        if (admins <= 1) throw PlantillasApiException.Conflict("No puedes desactivar ni quitar el rol al Ãºltimo Administrador global autorizado activo.");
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
        await ValidateInstitutionGrantAsync(r.InstitucionId, r.AccesoGlobalInstitucional, r.Rol == DocumentAuthorization.Administrador, ct);
        if(r.AccesoGlobalInstitucional) Confirm(r.ConfirmarAccesoGlobal);
        var email = r.Email.Trim(); if (await manager.FindByEmailAsync(email) != null) throw PlantillasApiException.Conflict("El correo ya estÃ¡ registrado.");
        var password = Temporary(); var user = new ApplicationUser { Email = email, UserName = email, EmailConfirmed = false, Activo = r.Activo, DebeCambiarPassword = true, CreadoEnUtc = DateTime.UtcNow, InstitucionId = r.InstitucionId, AccesoGlobalInstitucional = r.AccesoGlobalInstitucional };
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
        if(r.Rol != DocumentAuthorization.Administrador) user.AccesoGlobalInstitucional = false;
        var old = await manager.GetRolesAsync(user); Check(await manager.RemoveFromRolesAsync(user, old)); Check(await manager.AddToRoleAsync(user, r.Rol)); Check(await manager.UpdateSecurityStampAsync(user));
        Audit(actor, "UsuarioRolCambiado", id, detail: "Rol anterior: " + string.Join(", ", old) + "; nuevo: " + r.Rol); return await MapAsync(user);
    }, ct);
    public Task<AccesoTemporalDto> ResetAsync(string id, RestablecerUsuarioRequest r, CancellationToken ct) => writes.RunAsync(async () =>
    {
        var actor = await AdministratorAsync(ct); Confirm(r.Confirmado); if (actor == id) throw PlantillasApiException.Conflict("Para tu propia cuenta utiliza Cambiar contraseÃ±a.");
        var user = await FindAsync(id, ct); Version(user, r.Version); var password = Temporary(); var token = await manager.GeneratePasswordResetTokenAsync(user);
        Check(await manager.ResetPasswordAsync(user, token, password)); user.DebeCambiarPassword = true;
        Check(await manager.SetLockoutEndDateAsync(user, null)); Check(await manager.ResetAccessFailedCountAsync(user)); Check(await manager.UpdateSecurityStampAsync(user));
        Audit(actor, "UsuarioAccesoRestablecido", id); return new AccesoTemporalDto(await MapAsync(user), password);
    }, ct);

    private async Task ValidateInstitutionGrantAsync(long? institution, bool global, bool adminRole, CancellationToken ct)
    {
        if(global && !adminRole) throw PlantillasApiException.BadRequest("El acceso global requiere el rol Administrador y autorización explícita.");
        if(institution is { } id && !await db.Instituciones.AnyAsync(x=>x.Id==id && x.Activa,ct))
            throw PlantillasApiException.BadRequest("Selecciona una institución activa existente.");
    }
    public Task<UsuarioAdministrativoDto> InstitutionAsync(string id, UsuarioInstitucionRequest r, CancellationToken ct) => writes.RunAsync(async () =>
    {
        var actor=await AdministratorAsync(ct); Confirm(r.Confirmado); var user=await FindAsync(id,ct); Version(user,r.Version);
        await ValidateInstitutionGrantAsync(r.InstitucionId,r.AccesoGlobalInstitucional,await manager.IsInRoleAsync(user,DocumentAuthorization.Administrador),ct);
        await ProtectLastAsync(user,!r.AccesoGlobalInstitucional,ct);
        var oldInstitution=user.InstitucionId; var oldGlobal=user.AccesoGlobalInstitucional;
        user.InstitucionId=r.InstitucionId;user.AccesoGlobalInstitucional=r.AccesoGlobalInstitucional;
        Check(await manager.UpdateSecurityStampAsync(user));
        Audit(actor,"UsuarioAccesoInstitucionalCambiado",id,detail:$"Institución {oldInstitution?.ToString()??"sin asignar"} -> {r.InstitucionId?.ToString()??"sin asignar"}; global {oldGlobal} -> {r.AccesoGlobalInstitucional}. Sesiones revocadas.");
        return await MapAsync(user);
    },ct);
}
