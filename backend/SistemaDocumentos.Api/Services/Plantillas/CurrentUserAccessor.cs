using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SistemaDocumentos.Api.Data;

namespace SistemaDocumentos.Api.Services.Plantillas;

public sealed class CurrentUserAccessor(
    IHttpContextAccessor httpContextAccessor,
    IOptions<PlantillasOptions> options,
    ApplicationDbContext dbContext, SistemaDocumentos.Api.Services.Documentos.LoteExecutionActor actor)
{
    public async Task<string> GetRequiredUserIdAsync(CancellationToken cancellationToken)
    {
        var userId = httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor.UserId is { } workerUser)
        {
            if (!await dbContext.Users.AnyAsync(x => x.Id == workerUser && x.Activo && !x.DebeCambiarPassword, cancellationToken) ||
                !await (from ur in dbContext.UserRoles join r in dbContext.Roles on ur.RoleId equals r.Id
                    where ur.UserId == workerUser && (r.Name == "Administrador" || r.Name == "Emisor") select ur).AnyAsync(cancellationToken))
                throw new PlantillasApiException(403, "EmisiÃ³n no autorizada", "La cuenta del lote ya no tiene permiso para emitir.");
            userId = workerUser;
        }

        if (string.IsNullOrWhiteSpace(userId) && options.Value.AllowIntegrationUserFallback)
        {
            userId = options.Value.IntegrationUserId;
        }

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw PlantillasApiException.Unauthorized("Inicia sesiÃ³n para modificar plantillas.");
        }

        if (!await dbContext.Users.AnyAsync(x => x.Id == userId, cancellationToken))
        {
            throw PlantillasApiException.Unauthorized("El usuario de Identity no existe en esta base de datos.");
        }

        return userId;
    }

    public async Task<string> GetCacheOwnerAsync(CancellationToken ct)
    {
        var id=await GetRequiredUserIdAsync(ct);
        var user=await dbContext.Users.AsNoTracking().SingleAsync(x=>x.Id==id,ct);
        var value=System.Text.Encoding.UTF8.GetBytes($"{id}|{user.SecurityStamp}|{user.InstitucionId}|{user.AccesoGlobalInstitucional}");
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(value));
    }
}
