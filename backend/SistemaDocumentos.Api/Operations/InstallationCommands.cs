using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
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
        var migrate = args.Contains("--sd-migrate");
        var migrateEmpty = args.Contains("--sd-migrate-empty");
        var checkSchema = args.Contains("--sd-check-schema");
        var bootstrap = args.Contains("--sd-bootstrap-admin");
        var bootstrapInstallation = args.Contains("--sd-bootstrap-installation");
        var global = args.Contains("--sd-authorize-global-admin");
        var operations = new[] { migrate, migrateEmpty, checkSchema, bootstrap, bootstrapInstallation, global }.Count(active => active);
        if (operations == 0) return false;
        if (operations != 1) throw new InvalidOperationException("Ejecuta una operación de instalación a la vez.");
        using var scope = services.CreateScope();
        scope.ServiceProvider.GetRequiredService<InstitutionAccessScope>().ForQueueMaintenance();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        // Supabase only exposes its managed "postgres" database; the app keeps its tables in the
        // dedicated "sistemadocs" schema there. Allowed only with an explicit flag.
        var managedPostgres = args.Contains("--sd-managed-postgres") && db.Database.IsNpgsql() &&
            db.Database.GetDbConnection().Database == "postgres";
        if ((migrateEmpty || bootstrapInstallation) && !managedPostgres &&
            !Regex.IsMatch(db.Database.GetDbConnection().Database, @"\Asd_[a-z0-9_]{1,56}\z", RegexOptions.CultureInvariant))
            throw new InvalidOperationException("El alta inicial requiere una base exclusiva con prefijo sd_.");
        if (checkSchema)
        {
            var applied = await db.Database.GetAppliedMigrationsAsync();
            if (!db.Database.GetMigrations().SequenceEqual(applied))
                throw new InvalidOperationException("El historial del esquema difiere del paquete. Se requiere una migración supervisada.");
            Console.WriteLine("{\"operation\":\"check-schema\",\"status\":\"complete\"}");
            return true;
        }
        if (migrate || migrateEmpty)
        {
            if (migrateEmpty)
            {
                await db.Database.OpenConnectionAsync();
                await using var inspect = db.Database.GetDbConnection().CreateCommand();
                inspect.CommandText = db.Database.IsNpgsql()
                    ? "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = 'sistemadocs'"
                    : "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = DATABASE()";
                if (Convert.ToInt64(await inspect.ExecuteScalarAsync()) != 0)
                    throw new InvalidOperationException("La instalación nueva requiere una base vacía y exclusiva.");
            }
            await db.Database.MigrateAsync();
            Console.WriteLine("{\"operation\":\"migrate\",\"status\":\"complete\"}");
            return true;
        }
        await db.Database.OpenConnectionAsync();
        var key = "SistemaDocumentos:bootstrap:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(db.Database.GetDbConnection().Database)))[..24];
        try
        {
            await using var bootstrapLock = new DatabaseNamedLock(db, key);
            if (!await bootstrapLock.TryAcquireAsync(30, CancellationToken.None))
                throw new InvalidOperationException("Bootstrap ocupado; reintenta después.");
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
            var institutionName = bootstrapInstallation
                ? Environment.GetEnvironmentVariable("SISTEMADOCS_BOOTSTRAP_INSTITUTION")?.Trim() : null;
            if (bootstrapInstallation && (institutionName is not { Length: > 0 and <= 200 } ||
                !args.Contains("--confirm-global-access")))
                throw new InvalidOperationException("El alta inicial requiere nombre y autorización global explícita.");
            foreach (var role in new[] { DocumentAuthorization.Administrador, DocumentAuthorization.Disenador, DocumentAuthorization.Emisor, DocumentAuthorization.Consulta })
                if (!await roles.RoleExistsAsync(role) && !(await roles.CreateAsync(new IdentityRole(role))).Succeeded)
                    throw new InvalidOperationException("No fue posible crear los roles estructurales.");
            if ((await users.GetUsersInRoleAsync(DocumentAuthorization.Administrador)).Count != 0)
            {
                if (bootstrapInstallation) throw new InvalidOperationException("La base ya tiene un Administrador.");
                Console.WriteLine("{\"operation\":\"bootstrap\",\"status\":\"existing\"}"); return true;
            }
            var email = Environment.GetEnvironmentVariable("SISTEMADOCS_BOOTSTRAP_EMAIL")?.Trim();
            var password = Environment.GetEnvironmentVariable("SISTEMADOCS_BOOTSTRAP_PASSWORD");
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
                throw new InvalidOperationException("Bootstrap requiere email/password mediante entrada segura externa.");
            if (await users.FindByEmailAsync(email) is not null) throw new InvalidOperationException("La cuenta ya existe; no se promoverá silenciosamente.");
            await using var tx = await db.Database.BeginTransactionAsync();
            long? institutionId = null;
            if (institutionName is not null)
            {
                // Fresh migrations create a single placeholder. Keep its historical first version.
                var institutions = await db.Instituciones.Include(x => x.Versiones).Take(2).ToListAsync();
                if (institutions.Count != 1 || institutions[0] is not { Id: 1, Activa: true } initial ||
                    initial.Versiones.Count != 1 || initial.Versiones.Single() is not
                        { Id: 1, Numero: 1, Nombre: "Institución por configurar", Siglas: "LOCAL", LogoRecursoId: null } ||
                    await db.Plantillas.AnyAsync() || await db.Documentos.AnyAsync() || await db.Firmantes.AnyAsync())
                    throw new InvalidOperationException("El catálogo inicial difiere de la base recién migrada.");
                initial.Versiones.Add(new InstitucionVersion { Numero = 2, Nombre = institutionName, CreadoEn = DateTime.UtcNow });
                institutionId = initial.Id;
                await db.SaveChangesAsync();
            }
            var user = new ApplicationUser { Email = email, UserName = email, EmailConfirmed = true, Activo = true,
                DebeCambiarPassword = true, CreadoEnUtc = DateTime.UtcNow, InstitucionId = institutionId, AccesoGlobalInstitucional = bootstrapInstallation };
            if (!(await users.CreateAsync(user, password)).Succeeded || !(await users.AddToRoleAsync(user, DocumentAuthorization.Administrador)).Succeeded)
                throw new InvalidOperationException("Bootstrap no completado; verifica la política de contraseña.");
            db.Bitacoras.Add(new Bitacora { UsuarioId = user.Id, UsuarioIdentificador = email, Entidad = "Usuario", EntidadId = user.Id,
                Accion = "AdministradorInicialCreado", CreadoEn = DateTime.UtcNow, Detalle = "Bootstrap local one-shot; cambio de contraseña obligatorio." });
            if (institutionId is long initialId)
                db.Bitacoras.Add(new Bitacora { UsuarioId = user.Id, Entidad = "Institucion", EntidadId = initialId.ToString(),
                    Accion = "InstitucionInicialCreada", CreadoEn = DateTime.UtcNow,
                    Detalle = "Alta inicial y permiso global autorizado explícitamente por el operador local." });
            await db.SaveChangesAsync(); await tx.CommitAsync();
            Console.WriteLine("{\"operation\":\"bootstrap\",\"status\":\"created\",\"passwordChangeRequired\":true}"); return true;
        }
        finally
        {
            Environment.SetEnvironmentVariable("SISTEMADOCS_BOOTSTRAP_PASSWORD", null);
        }
    }
}
