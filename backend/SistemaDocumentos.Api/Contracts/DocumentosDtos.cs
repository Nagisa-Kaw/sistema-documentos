using System.Text.Json;

namespace SistemaDocumentos.Api.Contracts;

public sealed record VariableGeneracionDto(
    long Id,
    string Clave,
    string Tipo,
    string? Descripcion,
    bool Obligatoria,
    string? ValorPredeterminado,
    bool Automatica);

public sealed record PublicacionGeneracionDto(
    long Id,
    long PlantillaId,
    string Plantilla,
    long PlantillaVersionId,
    int Version,
    string TipoDocumento,
    decimal AnchoPt,
    decimal AltoPt,
    IReadOnlyList<VariableGeneracionDto> Variables);

public sealed record PrepararDocumentoRequest(
    long PublicacionPlantillaId,
    Dictionary<string, JsonElement>? Valores,
    DateTime? VenceEl);

public sealed record DocumentoBaseDto(long DocumentoOrigenId, string FolioOrigen, long PublicacionPlantillaId,
    IReadOnlyDictionary<string, string?> Valores, string Aviso);

public sealed record DocumentoPreparadoDto(
    Guid PreparacionId,
    string Folio,
    string CodigoValidacion,
    string UrlValidacion,
    decimal AnchoPt,
    decimal AltoPt,
    JsonElement DisenoResuelto,
    DateTime ExpiraEn);

[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record GenerarDocumentoRequest(Guid PreparacionId);

public sealed record DocumentoDatoDto(long VariableId, string Clave, string Tipo, string? Valor);

public sealed record DocumentoDto(
    long Id,
    string Folio,
    string TipoDocumento,
    string Plantilla,
    int VersionPlantilla,
    string Propietario,
    DateTime EmitidoEn,
    DateTime? VenceEl,
    string Estado,
    string CodigoValidacion,
    string UrlPdf,
    IReadOnlyList<DocumentoDatoDto>? Datos = null);
