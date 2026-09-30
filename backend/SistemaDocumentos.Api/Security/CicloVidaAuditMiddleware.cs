using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Firmantes;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Security;

// Alcance estricto: solo intentos de escritura del ciclo de vida; nunca body ni tokens.
public sealed class CicloVidaAuditMiddleware(RequestDelegate next, IServiceScopeFactory scopes, ILogger<CicloVidaAuditMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var match = Regex.Match(context.Request.Path.Value ?? "", @"^/api/documentos/(?<id>\d+)/(?<action>cancelar|revocar|reemision/(?:preparar|confirmar))/?$", RegexOptions.IgnoreCase);
        if (!HttpMethods.IsPost(context.Request.Method) || !match.Success) { await next(context); return; }
        var errorStatus = 0;
        try { await next(context); errorStatus = context.Response.StatusCode; }
        catch (Exception e)
        {
            // Mantener el mismo criterio HTTP que PlantillasExceptionHandler.
            var duplicate = e is DbUpdateException && e.ToString().Contains("Duplicate entry", StringComparison.OrdinalIgnoreCase);
            errorStatus = e is PlantillasApiException p ? p.StatusCode : duplicate ? 409 : 500;
            throw;
        }
        finally
        {
            if (errorStatus >= 400)
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    db.Bitacoras.Add(new Bitacora { Entidad = "Documento", EntidadId = match.Groups["id"].Value,
                        Accion = "CicloVidaIntentoFallido", UsuarioId = context.User.FindFirstValue(ClaimTypes.NameIdentifier),
                        CreadoEn = DateTime.UtcNow, IP = context.Connection.RemoteIpAddress?.ToString(),
                        DatosNuevos = JsonSerializer.Serialize(new { Accion = match.Groups["action"].Value, Resultado = "Rechazado", Http = errorStatus }) });
                    await db.SaveChangesAsync(CancellationToken.None);
                }
                catch (Exception e) { logger.LogError("No se pudo auditar un intento fallido del ciclo de vida ({ErrorType}); correlación {CorrelationId}", e.GetType().Name, context.TraceIdentifier); }
            }
        }
    }
}
