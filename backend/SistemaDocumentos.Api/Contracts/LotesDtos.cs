namespace SistemaDocumentos.Api.Contracts;

public sealed record ExcelCelda(string Valor, string? Error = null);
public sealed record ExcelFila(int Fila, IReadOnlyList<ExcelCelda> Celdas);
public sealed record ExcelHoja(string Nombre, IReadOnlyList<string> Encabezados, IReadOnlyList<ExcelFila> Filas);
public sealed record ExcelImportacion(Guid Id, DateTime ExpiraEn, IReadOnlyList<ExcelHoja> Hojas);
public sealed record LoteMapeoRequest(Guid ImportacionId, string Hoja, long PublicacionPlantillaId, Dictionary<string, int?> Mapeo);
public sealed record LoteCrearRequest(Guid Idempotencia, LoteMapeoRequest Configuracion, bool SoloValidas);
public sealed record FilaError(int Fila, string Columna, string Variable, string Motivo);
public sealed record FilaPrevia(int Fila, IReadOnlyList<string> Celdas, Dictionary<string, string?> Valores, IReadOnlyList<FilaError> Errores);
public sealed record LotePreview(int Total, int Validas, int Invalidas, IReadOnlyList<FilaPrevia> Filas);
public sealed record LoteFilaDto(int Fila, string Nombre, string Estado, string? Error, long? DocumentoId, string? Folio);
public sealed record LoteDto(Guid Id, string Plantilla, int Version, string Usuario, DateTime CreadoEn,
    DateTime? IniciadoEn, DateTime? FinalizadoEn, string Estado, int Total, int Exitosas, int Fallidas,
    IReadOnlyList<LoteFilaDto> Filas);
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record LoteConfirmarFilaRequest(Guid PreparacionId);
public sealed record LotePreparacionDto(DocumentoPreparadoDto? Preparado, long? DocumentoId);
