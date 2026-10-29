using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using SistemaDocumentos.Api.Models;

namespace SistemaDocumentos.Api.Security;

public static class MobileAuthentication
{
    public const string Scheme = "SistemaDocumentos.MobileBearer";
    public const string Selector = "SistemaDocumentos.ApiAuthentication";

    // Opaque Identity/Data Protection tickets, not JWT. Validate revocation on EVERY request.
    public static async Task ValidateAsync(HttpContext context, RequestDelegate next)
    {
        if (context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) &&
            context.User.Identity?.IsAuthenticated == true)
        {
            var signIn = context.RequestServices.GetRequiredService<SignInManager<ApplicationUser>>();
            var user = await signIn.ValidateSecurityStampAsync(context.User);
            if (user?.Activo != true || await signIn.UserManager.IsLockedOutAsync(user))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.Headers.CacheControl = "no-store";
                return;
            }
            context.Items["DebeCambiarPassword"] = user.DebeCambiarPassword;
        }
        await next(context);
    }
}
