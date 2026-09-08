using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SistemaDocumentos.Api.Data;

namespace SistemaDocumentos.Api.Services.Plantillas;

public sealed class CurrentUserAccessor(
    IHttpContextAccessor httpContextAccessor,
    IOptions<PlantillasOptions> options,
    ApplicationDbContext dbContext)
{
    public async Task<string> GetRequiredUserIdAsync(CancellationToken cancellationToken)
    {
        var userId = httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId) && options.Value.AllowIntegrationUserFallback)
        {
            userId = options.Value.IntegrationUserId;
        }

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw PlantillasApiException.Unauthorized("Inicia sesión para modificar plantillas.");
        }

        if (!await dbContext.Users.AnyAsync(x => x.Id == userId, cancellationToken))
        {
            throw PlantillasApiException.Unauthorized("El usuario de Identity no existe en esta base de datos.");
        }

        return userId;
    }
}
