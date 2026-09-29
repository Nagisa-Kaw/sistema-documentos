using Microsoft.AspNetCore.Identity;
using SistemaDocumentos.Api.Models;

namespace SistemaDocumentos.Api.Security;

public static class DevelopmentIdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration)
    {
        using var scope = services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = new[]
        {
            DocumentAuthorization.Administrador,
            DocumentAuthorization.Disenador,
            DocumentAuthorization.Emisor,
            DocumentAuthorization.Consulta
        };

        foreach (var role in roles)
        {
            if (await roleManager.RoleExistsAsync(role)) continue;
            var result = await roleManager.CreateAsync(new IdentityRole(role));
            if (!result.Succeeded) throw new InvalidOperationException($"No se pudo crear el rol {role}.");
        }

        // Solo se crean cuentas cuyos datos llegaron por User Secrets de Development.
        foreach (var entry in configuration.GetSection("DevelopmentUsers").GetChildren())
        {
            var email = entry["Email"]?.Trim();
            var password = entry["Password"];
            var role = entry["Role"]?.Trim();
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) ||
                string.IsNullOrWhiteSpace(role) || !roles.Contains(role)) continue;

            var user = await userManager.FindByEmailAsync(email);
            if (user is null)
            {
                user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, CreadoEnUtc = DateTime.UtcNow };
                var created = await userManager.CreateAsync(user, password);
                if (!created.Succeeded) throw new InvalidOperationException($"No se pudo crear la cuenta local {entry.Key}.");
                var assigned = await userManager.AddToRoleAsync(user, role);
                if (!assigned.Succeeded) throw new InvalidOperationException($"No se pudo asignar el rol {role}.");
            }
            // Una cuenta existente se administra en la Web: no restaurar roles ni estado al reiniciar.
        }
    }
}
