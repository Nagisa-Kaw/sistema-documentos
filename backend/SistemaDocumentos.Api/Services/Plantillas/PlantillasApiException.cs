namespace SistemaDocumentos.Api.Services.Plantillas;

public sealed class PlantillasApiException(int statusCode, string title, string detail) : Exception(detail)
{
    public int StatusCode { get; } = statusCode;
    public string Title { get; } = title;

    public static PlantillasApiException BadRequest(string detail) => new(StatusCodes.Status400BadRequest, "Solicitud inválida", detail);
    public static PlantillasApiException Unauthorized(string detail) => new(StatusCodes.Status401Unauthorized, "Usuario requerido", detail);
    public static PlantillasApiException NotFound(string detail) => new(StatusCodes.Status404NotFound, "No encontrado", detail);
    public static PlantillasApiException Conflict(string detail) => new(StatusCodes.Status409Conflict, "Conflicto", detail);
}
