using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace SistemaDocumentos.Api.Contracts;

public sealed record CambioEstadoRequest([Required, MaxLength(40)] string Motivo, [MaxLength(2000)] string? Observacion, bool Confirmado);
public sealed record ReemisionPrepararRequest(Guid Idempotencia, long PublicacionPlantillaId,
    Dictionary<string, JsonElement>? Valores, DateTime? VenceEl, bool CancelarOriginal,
    [Required, MaxLength(40)] string Motivo, [MaxLength(2000)] string? Observacion, bool Confirmado);
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record ReemisionConfirmarRequest(Guid Idempotencia, Guid PreparacionId);
public sealed record ReemisionPreparadaDto(Guid Idempotencia, DocumentoPreparadoDto? Preparado, long? DocumentoId);
public sealed record ReemisionDatosDto(DocumentoDto Documento, long PublicacionPlantillaId, long? DocumentoSucesorId);
public sealed record DocumentoEventoDto(string Tipo, DateTime Fecha, string? EstadoAnterior, string? EstadoNuevo,
    string? Motivo, string? Observacion, string? Usuario, string? Detalle);
public sealed record DocumentoRelacionDto(long DocumentoOrigenId, string FolioOrigen, long DocumentoDestinoId,
    string FolioDestino, string Tipo, DateTime CreadoEn);
public sealed record DocumentoHistorialDto(DocumentoDto Documento, IReadOnlyList<DocumentoEventoDto> Eventos,
    int TotalValidaciones, DateTime? UltimaValidacion, IReadOnlyList<DocumentoRelacionDto> Relaciones);
