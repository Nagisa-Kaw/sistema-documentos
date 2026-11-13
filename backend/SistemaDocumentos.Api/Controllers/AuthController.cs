using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Models;
using SistemaDocumentos.Api.Services.Plantillas;
using SistemaDocumentos.Api.Services.Usuarios;

namespace SistemaDocumentos.Api.Controllers;

[ApiController]
[Route("api/auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthController(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager,
    AccountWriteLock writes, UsuariosService users) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting("auth-login")]
    [HttpPost("login")]
    public async Task<ActionResult<UsuarioActualDto>> Login(LoginRequest request, CancellationToken ct)
    {
        var user = await writes.RunAsync(async () =>
        {
            var found = await userManager.FindByEmailAsync(request.Email.Trim());
            var result = found?.Activo == true ? await signInManager.CheckPasswordSignInAsync(found, request.Password, lockoutOnFailure: true) : null;
            if (found == null || result?.Succeeded != true) { users.Audit(found?.Id, "LoginFallido", found?.Id, "Rechazado"); return null; }
            found.UltimoAccesoUtc = DateTime.UtcNow; UsuariosService.Check(await userManager.UpdateAsync(found));
            users.Audit(found.Id, "LoginExitoso", found.Id); return found;
        }, ct);
        if (user == null) return Unauthorized();
        await signInManager.SignInAsync(user, isPersistent: false);
        return Ok(new UsuarioActualDto(user.Email ?? "", (await userManager.GetRolesAsync(user)).ToArray(), user.DebeCambiarPassword, user.Id, user.InstitucionId, user.AccesoGlobalInstitucional));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<UsuarioActualDto>> Me()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Unauthorized();
        return Ok(new UsuarioActualDto(user.Email ?? string.Empty, (await userManager.GetRolesAsync(user)).ToArray(), user.DebeCambiarPassword, user.Id, user.InstitucionId, user.AccesoGlobalInstitucional));
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await writes.RunAsync(async () => { var user = await userManager.GetUserAsync(User); users.Audit(user?.Id, "Logout", user?.Id); return true; }, ct);
        await signInManager.SignOutAsync();
        return NoContent();
    }

    [Authorize, HttpPost("cambiar-password")]
    public async Task<IActionResult> ChangePassword(CambiarPasswordRequest r, CancellationToken ct)
    {
        if (r.Nueva != r.Confirmacion) throw PlantillasApiException.BadRequest("La confirmación no coincide.");
        var user = await writes.RunAsync(async () =>
        {
            var current = await signInManager.ValidateSecurityStampAsync(User);
            if (current?.Activo != true) throw PlantillasApiException.Unauthorized("Inicia sesión nuevamente.");
            if (await userManager.CheckPasswordAsync(current, r.Nueva)) throw PlantillasApiException.BadRequest("La nueva contraseña debe ser diferente de la actual.");
            UsuariosService.Check(await userManager.ChangePasswordAsync(current, r.Actual, r.Nueva));
            current.DebeCambiarPassword = false; UsuariosService.Check(await userManager.UpdateAsync(current));
            users.Audit(current.Id, "UsuarioPasswordCambiado", current.Id); return current;
        }, ct);
        await signInManager.SignInAsync(user, isPersistent: false); return NoContent();
    }
}
