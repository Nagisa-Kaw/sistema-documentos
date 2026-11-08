using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models;
using SistemaDocumentos.Api.Models.Plantillas;
using SistemaDocumentos.Api.Models.Firmantes;
using SistemaDocumentos.Api.Security;

namespace SistemaDocumentos.Api.Operations;

// Explicit one-shot commands from the published executable, never a public setup endpoint
// and never automatic migrations/bootstrap during an ordinary service start.
public static class InstallationCommands
{
    public static async Task<bool> TryRunAsync(string[] args, IServiceProvider services, IConfiguration configuration)
    {
        var migrate = args.Contains("--sd-migrate"); var bootstrap = args.Contains("--sd-bootstrap-admin"); var global = args.Contains("--sd-authorize-global-admin");
        if (!migrate && !bootstrap && !global) return false;
        if (new[]{migrate,bootstrap,global}.Count(x=>x) != 1) throw new InvalidOperationException("Ejecuta migración y bootstrap por separado.");
        using var scope = services.CreateScope();
        scope.ServiceProvider.GetRequiredService<InstitutionAccessScope>().ForQueueMaintenance();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (migrate)
        {
            await db.Database.MigrateAsync();
            Console.WriteLine("{\"operation\":\"migrate\",\"status\":\"complete\"}"); return true;
        }
        await db.Database.OpenConnectionAsync();
        var key = "SistemaDocumentos:bootstrap:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(db.Database.GetDbConnection().Database)))[..24];
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT GET_LOCK(@name, 30)";
        var parameter = command.CreateParameter(); parameter.ParameterName = "@name"; parameter.Value = key; command.Parameters.Add(parameter);
        if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 1) throw new InvalidOperationException("Bootstrap ocupado; reintenta después.");
        try
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            if (global)
            {
                if (!args.Contains("--confirm-global-access")) throw new InvalidOperationException("La autorización global requiere confirmación administrativa local explícita.");
                var id = Environment.GetEnvironmentVariable("SISTEMADOCS_GLOBAL_ADMIN_ID");
                var existing = string.IsNullOrWhiteSpace(id) ? null : await users.FindByIdAsync(id);
                if (existing?.Activo != true || !await users.IsInRoleAsync(existing, DocumentAuthorization.Administrador))
                    throw new InvalidOperationException("Selecciona por ID una cuenta Administrador activa existente; no se crean ni promueven cuentas.");
                await using var grantTransaction = await db.Database.BeginTransactionAsync();
                existing.AccesoGlobalInstitucional = true;
                if (!(await users.UpdateSecurityStampAsync(existing)).Succeeded) throw new InvalidOperationException("No se pudo autorizar la cuenta; no continúes la activación.");
                db.Bitacoras.Add(new Bitacora { UsuarioId=existing.Id, Entidad="Usuario", EntidadId=existing.Id, Accion="AccesoGlobalAutorizadoLocalmente", CreadoEn=DateTime.UtcNow, Detalle="Comando administrativo local explícito; sesiones revocadas; sin asignación de documentos históricos." });
                await db.SaveChangesAsync(); await grantTransaction.CommitAsync();
                Console.WriteLine("{\"operation\":\"authorize-global-admin\",\"status\":\"complete\"}"); return true;
            }
            foreach (var role in new[] { DocumentAuthorization.Administrador, DocumentAuthorization.Disenador, DocumentAuthorization.Emisor, DocumentAuthorization.Consulta })
                if (!await roles.RoleExistsAsync(role) && !(await roles.CreateAsync(new IdentityRole(role))).Succeeded)
                    throw new InvalidOperationException("No fue posible crear los roles estructurales.");
            if ((await users.GetUsersInRoleAsync(DocumentAuthorization.Administrador)).Count != 0)
            { Console.WriteLine("{\"operation\":\"bootstrap\",\"status\":\"existing\"}"); return true; }
            var email = Environment.GetEnvironmentVariable("SISTEMADOCS_BOOTSTRAP_EMAIL")?.Trim();
            var password = Environment.GetEnvironmentVariable("SISTEMADOCS_BOOTSTRAP_PASSWORD");
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
                throw new InvalidOperationException("Bootstrap requiere email/password mediante entrada segura externa.");
            if (await users.FindByEmailAsync(email) is not null) throw new InvalidOperationException("La cuenta ya existe; no se promoverá silenciosamente.");
            await using var tx = await db.Database.BeginTransactionAsync();
            var user = new ApplicationUser { Email = email, UserName = email, EmailConfirmed = true, Activo = true,
                DebeCambiarPassword = true, CreadoEnUtc = DateTime.UtcNow };
            if (!(await users.CreateAsync(user, password)).Succeeded || !(await users.AddToRoleAsync(user, DocumentAuthorization.Administrador)).Succeeded)
                throw new InvalidOperationException("Bootstrap no completado; verifica la política de contraseña.");
            db.Bitacoras.Add(new Bitacora { UsuarioId = user.Id, UsuarioIdentificador = email, Entidad = "Usuario", EntidadId = user.Id,
                Accion = "AdministradorInicialCreado", CreadoEn = DateTime.UtcNow, Detalle = "Bootstrap local one-shot; cambio de contraseña obligatorio." });
            await db.SaveChangesAsync(); await tx.CommitAsync();
            Console.WriteLine("{\"operation\":\"bootstrap\",\"status\":\"created\",\"passwordChangeRequired\":true}"); return true;
        }
        finally
        {
            command.CommandText = "SELECT RELEASE_LOCK(@name)"; await command.ExecuteScalarAsync();
            Environment.SetEnvironmentVariable("SISTEMADOCS_BOOTSTRAP_PASSWORD", null);
        }
    }
}
