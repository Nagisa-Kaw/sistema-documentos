using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;

namespace SistemaDocumentos.Web.Security;

public sealed record ApiAccountState(string Email, string[] Roles, bool DebeCambiarPassword, string Id);

public sealed class AccountCookieEvents(IHttpClientFactory clients, ILogger<AccountCookieEvents> logger) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "api/auth/me");
            request.Headers.TryAddWithoutValidation("Cookie", context.Request.Headers.Cookie.ToString());
            using var response = await clients.CreateClient("ApiAuth").SendAsync(request, context.HttpContext.RequestAborted);
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                context.RejectPrincipal(); await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme); return;
            }
            response.EnsureSuccessStatusCode();
            var state = await response.Content.ReadFromJsonAsync<ApiAccountState>(context.HttpContext.RequestAborted);
            if (state == null) throw new HttpRequestException();
            context.HttpContext.Items["DebeCambiarPassword"] = state.DebeCambiarPassword;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            // No aceptar claims en caché si no se puede comprobar la revocación.
            context.RejectPrincipal(); context.HttpContext.Items["AuthUnavailable"] = true;
            logger.LogWarning("No se pudo comprobar la sesión con la API.");
        }
    }
}
