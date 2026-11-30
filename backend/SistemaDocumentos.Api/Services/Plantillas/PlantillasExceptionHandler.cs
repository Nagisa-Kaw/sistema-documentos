using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace SistemaDocumentos.Api.Services.Plantillas;

public sealed class PlantillasExceptionHandler(ILogger<PlantillasExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var apiException = exception as PlantillasApiException;
        var duplicate = exception is DbUpdateException && exception.ToString().Contains("Duplicate entry", StringComparison.OrdinalIgnoreCase);
        var status = apiException?.StatusCode ?? (duplicate ? StatusCodes.Status409Conflict : StatusCodes.Status500InternalServerError);
        var title = apiException?.Title ?? (duplicate ? "Conflicto de datos" : "Error interno");
        var detail = apiException?.Message ?? (duplicate
            ? "Otro proceso creó un registro con la misma clave. Actualiza la información e intenta de nuevo."
            : "Ocurrió un error inesperado al procesar la solicitud.");

        if (status >= 500)
        {
            logger.LogError("Error no controlado {ErrorType}; correlación {CorrelationId}", exception.GetType().Name, context.TraceIdentifier);
        }

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Extensions = { ["correlationId"] = context.TraceIdentifier }
        }, cancellationToken);
        return true;
    }
}
