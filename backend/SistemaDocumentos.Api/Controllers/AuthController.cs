using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Models;

namespace SistemaDocumentos.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting("auth-login")]
    [HttpPost("login")]
    public async Task<ActionResult<UsuarioActualDto>> Login(LoginRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null) return Unauthorized();

        var result = await signInManager.PasswordSignInAsync(user, request.Password, isPersistent: false, lockoutOnFailure: true);
        if (!result.Succeeded) return Unauthorized();

        return Ok(new UsuarioActualDto(user.Email ?? string.Empty, (await userManager.GetRolesAsync(user)).ToArray()));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<UsuarioActualDto>> Me()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Unauthorized();
        return Ok(new UsuarioActualDto(user.Email ?? string.Empty, (await userManager.GetRolesAsync(user)).ToArray()));
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return NoContent();
    }
}
