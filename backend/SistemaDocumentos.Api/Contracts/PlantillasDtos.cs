using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace SistemaDocumentos.Api.Contracts;

public sealed record CrearPlantillaRequest(
    [param: Required, StringLength(150, MinimumLength = 1)] string Nombre,
    [param: StringLength(500)] string? Descripcion);

public sealed record CrearVersionPlantillaRequest(
    [param: Range(1, int.MaxValue)] int Numero,
    [param: Range(1, long.MaxValue)] long TipoDocumentoId,
    [param: Range(1, long.MaxValue)] long InstitucionVersionId,
    [param: Range(typeof(decimal), "1", "100000")] decimal AnchoPt,
    [param: Range(typeof(decimal), "1", "100000")] decimal AltoPt,
    [param: StringLength(4000)] string? NotasCambio,
    JsonElement Diseno,
    IReadOnlyCollection<AsociarVariableRequest>? Variables);

public sealed record GuardarDisenoRequest(JsonElement Diseno);
public sealed record PreviewOficioRequest(JsonElement Diseno, long InstitucionVersionId, IReadOnlyDictionary<string, string>? Valores);

public sealed record AsociarVariableRequest(
    [param: Range(1, long.MaxValue)] long VariableId,
    bool Obligatoria = true,
    string? ValorPredeterminado = null);

public sealed record AsociarVariablesRequest(
    [param: Required] IReadOnlyCollection<AsociarVariableRequest> Variables);

public sealed record PlantillaResumenDto(
    long Id,
    string Nombre,
    string? Descripcion,
    DateTime CreadoEn,
    int TotalVersiones,
    int? UltimaVersion);

public sealed record PlantillaDto(
    long Id,
    string Nombre,
    string? Descripcion,
    string CreadoPorUsuarioId,
    DateTime CreadoEn,
    IReadOnlyCollection<PlantillaVersionResumenDto> Versiones);

public sealed record PlantillaVersionResumenDto(
    long Id,
    int Numero,
    DateTime CreadoEn,
    string? NotasCambio,
    decimal AnchoPt,
    decimal AltoPt,
    bool Publicada,
    bool Activa);

public sealed record PlantillaVersionDto(
    long Id,
    long PlantillaId,
    int Numero,
    long TipoDocumentoId,
    string TipoDocumento,
    long InstitucionVersionId,
    string Institucion,
    long DisenoRecursoId,
    RecursoDto DisenoRecurso,
    decimal AnchoPt,
    decimal AltoPt,
    string CreadoPorUsuarioId,
    DateTime CreadoEn,
    string? NotasCambio,
    bool Publicada,
    bool Activa,
    IReadOnlyCollection<VariablePlantillaDto> Variables);

public sealed record RecursoDto(
    long Id,
    string NombreOriginal,
    string NombreAlmacenado,
    string Extension,
    string Mime,
    long Bytes,
    string Uri,
    string Sha256,
    DateTime CreadoEn);

public sealed record VariableDto(
    long Id,
    string Clave,
    string Tipo,
    string? Descripcion,
    JsonElement? Configuracion);

public sealed record VariablePlantillaDto(
    long Id,
    string Clave,
    string Tipo,
    bool Obligatoria,
    string? ValorPredeterminado);

public sealed record PublicacionPlantillaDto(
    long Id,
    long PlantillaVersionId,
    int NumeroVersion,
    string PublicadoPorUsuarioId,
    DateTime PublicadaEn,
    bool Activa);

public sealed record CatalogoDto(long Id, string Nombre, string? Detalle = null, long? InstitucionId = null);
