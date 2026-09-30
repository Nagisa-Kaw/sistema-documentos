using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Web.Models;
using SistemaDocumentos.Web.Security;

namespace SistemaDocumentos.Web.Controllers;

public sealed class CuentaController(IHttpClientFactory clientFactory, ILogger<CuentaController> logger) : Controller
{
    [AllowAnonymous]
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return LocalRedirect(HttpContext.Items["DebeCambiarPassword"] is true ? "/Cuenta/CambiarPassword" : Url.IsLocalUrl(returnUrl) ? returnUrl : "/");
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth-login")]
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
                var state = await response.Content.ReadFromJsonAsync<ApiAccountState>(cancellationToken);
                if (state?.DebeCambiarPassword == true) return RedirectToAction(nameof(CambiarPassword));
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
        ModelState.Remove(nameof(model.Password));
        return View(model);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/logout");
            request.Headers.TryAddWithoutValidation("Cookie", Request.Headers.Cookie.ToString()); request.Headers.Add("X-SistemaDocs-Request", "1");
            using var response = await clientFactory.CreateClient("ApiAuth").SendAsync(request, ct);
            if (!response.IsSuccessStatusCode && response.StatusCode != HttpStatusCode.Unauthorized) logger.LogWarning("No se pudo registrar el cierre de sesión en la API.");
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { logger.LogWarning("API no disponible durante cierre local de sesión."); }
        await HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        return RedirectToAction(nameof(Login));
    }

    [Authorize, HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult CambiarPassword() => View(new CambiarPasswordViewModel());

    [Authorize, HttpPost, ValidateAntiForgeryToken, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> CambiarPassword(CambiarPasswordViewModel model, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/cambiar-password") { Content = JsonContent.Create(new { model.Actual, model.Nueva, model.Confirmacion }) };
                request.Headers.TryAddWithoutValidation("Cookie", Request.Headers.Cookie.ToString()); request.Headers.Add("X-SistemaDocs-Request", "1");
                using var response = await clientFactory.CreateClient("ApiAuth").SendAsync(request, ct);
                if (response.IsSuccessStatusCode)
                {
                    if (response.Headers.TryGetValues("Set-Cookie", out var cookies)) foreach (var cookie in cookies) Response.Headers.Append("Set-Cookie", cookie);
                    return LocalRedirect("/");
                }
                ModelState.AddModelError("", "No se pudo cambiar la contraseña. Verifica la actual y usa una nueva distinta de al menos 12 caracteres con mayúscula, minúscula, número y símbolo.");
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { ModelState.AddModelError("", "El servicio no está disponible. Intenta nuevamente."); }
        }
        if (!ModelState.IsValid && !ModelState.TryGetValue("", out _)) ModelState.AddModelError("", "Completa todos los campos; la nueva contraseña y su confirmación deben coincidir y tener al menos 12 caracteres.");
        model.Actual = model.Nueva = model.Confirmacion = "";
        foreach (var name in new[] { nameof(model.Actual), nameof(model.Nueva), nameof(model.Confirmacion) }) ModelState.Remove(name);
        return View(model);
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
