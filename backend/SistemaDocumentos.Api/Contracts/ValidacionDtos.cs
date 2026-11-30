namespace SistemaDocumentos.Api.Contracts;

// Contrato deliberadamente reducido para consultas anónimas.
public sealed record ValidacionDocumentoDto(
    bool EsValido,
    string Resultado,
    string? Folio,
    string? Estado,
    string? TipoDocumento,
    string? Institucion,
    DateTime? EmitidoEn,
    DateTime? VenceEl,
    DateTime? EstadoCambiadoEn = null);
