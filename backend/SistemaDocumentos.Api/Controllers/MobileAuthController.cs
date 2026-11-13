using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Models;
using SistemaDocumentos.Api.Security;
using SistemaDocumentos.Api.Services.Plantillas;
using SistemaDocumentos.Api.Services.Usuarios;

namespace SistemaDocumentos.Api.Controllers;

[ApiController, Route("api/mobile/auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MobileAuthController(SignInManager<ApplicationUser> signIn, UserManager<ApplicationUser> users,
    AccountWriteLock writes, UsuariosService accounts, IOptionsMonitor<BearerTokenOptions> options) : ControllerBase
{
    public sealed record RefreshRequest([Required, MaxLength(16384)] string RefreshToken);

    [HttpPost("login"), AllowAnonymous, EnableRateLimiting("auth-login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        var user = await writes.RunAsync(async () =>
        {
            var found = await users.FindByEmailAsync(request.Email.Trim());
            var result = found?.Activo == true ? await signIn.CheckPasswordSignInAsync(found, request.Password, true) : null;
            if (found is null || result?.Succeeded != true) { accounts.Audit(found?.Id, "LoginMovilFallido", found?.Id, "Rechazado"); return null; }
            found.UltimoAccesoUtc = DateTime.UtcNow; UsuariosService.Check(await users.UpdateAsync(found));
            accounts.Audit(found.Id, "LoginMovilExitoso", found.Id); return found;
        }, ct);
        if (user is null) return Unauthorized();
        return SignIn(await signIn.CreateUserPrincipalAsync(user), MobileAuthentication.Scheme);
    }

    [HttpPost("refresh"), AllowAnonymous, EnableRateLimiting("auth-login")]
    public async Task<IActionResult> Refresh(RefreshRequest request)
    {
        var ticket = options.Get(MobileAuthentication.Scheme).RefreshTokenProtector.Unprotect(request.RefreshToken);
        if (ticket?.Properties.ExpiresUtc is not { } expiry || expiry <= DateTimeOffset.UtcNow) return Unauthorized();
        var user = await signIn.ValidateSecurityStampAsync(ticket.Principal);
        if (user?.Activo != true || await users.IsLockedOutAsync(user)) return Unauthorized();
        return SignIn(await signIn.CreateUserPrincipalAsync(user), MobileAuthentication.Scheme);
    }

    [HttpGet("me"), Authorize(AuthenticationSchemes = MobileAuthentication.Scheme)]
    public async Task<IActionResult> Me()
    {
        var user = await users.GetUserAsync(User);
        return user is null ? Unauthorized() : Ok(new UsuarioActualDto(user.Email ?? "", (await users.GetRolesAsync(user)).ToArray(), user.DebeCambiarPassword, user.Id, user.InstitucionId, user.AccesoGlobalInstitucional));
    }

    [HttpPost("logout"), Authorize(AuthenticationSchemes = MobileAuthentication.Scheme)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await writes.RunAsync(async () =>
        {
            var user = await users.GetUserAsync(User) ?? throw PlantillasApiException.Unauthorized("Inicia sesión nuevamente.");
            // Persistent revocation without a second session store: also invalidates other devices/Web.
            UsuariosService.Check(await users.UpdateSecurityStampAsync(user));
            accounts.Audit(user.Id, "LogoutMovil", user.Id, "Sesiones invalidadas"); return true;
        }, ct);
        return NoContent();
    }

    [HttpPost("cambiar-password"), Authorize(AuthenticationSchemes = MobileAuthentication.Scheme)]
    public async Task<IActionResult> Password(CambiarPasswordRequest r, CancellationToken ct)
    {
        if (r.Nueva != r.Confirmacion) throw PlantillasApiException.BadRequest("La confirmación no coincide.");
        await writes.RunAsync(async () =>
        {
            var user = await signIn.ValidateSecurityStampAsync(User) ?? throw PlantillasApiException.Unauthorized("Inicia sesión nuevamente.");
            if (await users.CheckPasswordAsync(user, r.Nueva)) throw PlantillasApiException.BadRequest("Usa una contraseña diferente.");
            UsuariosService.Check(await users.ChangePasswordAsync(user, r.Actual, r.Nueva));
            user.DebeCambiarPassword = false; UsuariosService.Check(await users.UpdateAsync(user));
            accounts.Audit(user.Id, "UsuarioPasswordCambiado", user.Id); return true;
        }, ct);
        // Security stamp changed: client must sign in again, never keep the old ticket.
        return NoContent();
    }
}
