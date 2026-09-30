using SistemaDocumentos.Api.Models.Plantillas;

namespace SistemaDocumentos.Api.Models.Documentos;

public sealed class Lote
{
    public Guid Id { get; set; }
    public long PublicacionPlantillaId { get; set; }
    public PublicacionPlantilla PublicacionPlantilla { get; set; } = null!;
    public required string CreadoPorUsuarioId { get; set; }
    public ApplicationUser CreadoPorUsuario { get; set; } = null!;
    public DateTime CreadoEn { get; set; }
    public DateTime? IniciadoEn { get; set; }
    public DateTime? FinalizadoEn { get; set; }
    public string Estado { get; set; } = "Preparado";
    public required string SolicitudHash { get; set; }
    public DateTime? UltimaAsignacionEn { get; set; }
    // Históricos: null significa que entonces no se conservó la referencia de entrada.
    public string? ArchivoNombre { get; set; }
    public string? ArchivoSha256 { get; set; }
    public long? ArchivoBytes { get; set; }
    public List<LoteDetalle> Detalles { get; set; } = [];
}

public sealed class LoteDetalle
{
    public long Id { get; set; }
    public Guid LoteId { get; set; }
    public Lote Lote { get; set; } = null!;
    public int Fila { get; set; }
    public string Estado { get; set; } = "Pendiente";
    public string? Error { get; set; }
    public long? DocumentoId { get; set; }
    public Documento? Documento { get; set; }
    // Snapshot de entrada y preparación recuperable; no es un catálogo de variables duplicado.
    public required string ValoresJson { get; set; }
    public string? PreparacionJson { get; set; }
    public Guid? ProcesamientoToken { get; set; }
    public DateTime? LeaseHasta { get; set; }
    public DateTime? ProximoIntentoEn { get; set; }
    public DateTime? IniciadoEn { get; set; }
    public DateTime? FinalizadoEn { get; set; }
    public int Intentos { get; set; }
    public bool Reintentable { get; set; }
}
