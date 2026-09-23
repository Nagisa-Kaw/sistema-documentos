using SistemaDocumentos.Api.Models.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Documentos;

public static class DocumentoEstados
{
    public static EstadoDocumento Actual(EstadoDocumento guardado, DateTime? venceEl, DateTime ahoraUtc) => guardado switch
    {
        EstadoDocumento.Cancelado or EstadoDocumento.Revocado or EstadoDocumento.Vencido => guardado,
        _ when venceEl.HasValue && venceEl <= ahoraUtc => EstadoDocumento.Vencido,
        _ => EstadoDocumento.Vigente
    };

    public static void ValidarTransicion(EstadoDocumento actual, EstadoDocumento destino)
    {
        if (actual != EstadoDocumento.Vigente || destino is not (EstadoDocumento.Cancelado or EstadoDocumento.Revocado))
            throw PlantillasApiException.Conflict("Solo un documento vigente puede cancelarse o revocarse. No se permite reactivar ni invalidar nuevamente un documento terminado.");
    }

    public static readonly IReadOnlyDictionary<string, string> Motivos = new Dictionary<string, string>
    {
        ["ErrorDatos"] = "Error en datos", ["Duplicado"] = "Documento duplicado",
        ["EmisionIncorrecta"] = "Emisión incorrecta", ["SolicitudAdministrativa"] = "Solicitud administrativa",
        ["Sustitucion"] = "Sustitución", ["Otro"] = "Otro"
    };
    public static void ValidarMotivo(string? motivo, string? observacion)
    {
        if (motivo is null || !Motivos.ContainsKey(motivo) || observacion?.Length > 2000 ||
            (motivo == "Otro" && string.IsNullOrWhiteSpace(observacion)))
            throw PlantillasApiException.BadRequest("Selecciona un motivo válido. Otro requiere descripción; la observación admite hasta 2000 caracteres.");
    }
}
