using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Web.Models;

namespace SistemaDocumentos.Web.Controllers;

public sealed class CuentaController(IHttpClientFactory clientFactory, ILogger<CuentaController> logger) : Controller
{
    [AllowAnonymous]
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl : "/");
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(model);

        try
        {
            var client = clientFactory.CreateClient("ApiAuth");
            using var response = await client.PostAsJsonAsync("api/auth/login",
                new { email = model.Email.Trim(), password = model.Password }, cancellationToken);
            if (response.IsSuccessStatusCode && response.Headers.TryGetValues("Set-Cookie", out var cookies))
            {
                foreach (var cookie in cookies) Response.Headers.Append("Set-Cookie", cookie);
                return LocalRedirect(Url.IsLocalUrl(model.ReturnUrl) ? model.ReturnUrl : "/");
            }

            ModelState.AddModelError(string.Empty, response.StatusCode == HttpStatusCode.TooManyRequests
                ? "Demasiados intentos. Espera un minuto e intenta de nuevo."
                : "No se pudo iniciar sesión. Revisa tus datos.");
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning("La API de autenticación no está disponible.");
            ModelState.AddModelError(string.Empty, "El acceso no está disponible por ahora. Intenta más tarde.");
        }

        model.Password = string.Empty;
        return View(model);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Denegado()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }
}
