namespace SistemaDocumentos.Api.Models.Documentos;

// Generaliza CancelacionDocumento del modelo conceptual: un único historial terminal.
public sealed class DocumentoEstadoHistorial
{
    public long Id { get; set; }
    public long DocumentoId { get; set; }
    public EstadoDocumento EstadoAnterior { get; set; }
    public EstadoDocumento EstadoNuevo { get; set; }
    public required string Motivo { get; set; }
    public string? Observacion { get; set; }
    public required string CambiadoPorUsuarioId { get; set; }
    public DateTime CambiadoEn { get; set; }
    public Documento Documento { get; set; } = null!;
    public ApplicationUser Usuario { get; set; } = null!;
}

public enum TipoRelacionDocumento { Reemite, Sustituye }
public sealed class DocumentoRelacion
{
    public long DocumentoOrigenId { get; set; }
    public long DocumentoDestinoId { get; set; }
    public TipoRelacionDocumento TipoRelacion { get; set; }
    public DateTime CreadoEn { get; set; }
    public required string CreadoPorUsuarioId { get; set; }
    public Documento Origen { get; set; } = null!;
    public Documento Destino { get; set; } = null!;
    public ApplicationUser Usuario { get; set; } = null!;
}

// Registro operativo durable, equivalente al patrón de preparación/idempotencia del lote.
// Los JSON internos nunca se devuelven como entidad ni se incluyen en la bitácora.
public sealed class ReemisionSolicitud
{
    public Guid Id { get; set; }
    public long DocumentoOrigenId { get; set; }
    public required string CreadoPorUsuarioId { get; set; }
    public required string SolicitudHash { get; set; }
    public bool CancelarOriginal { get; set; }
    public required string Motivo { get; set; }
    public string? Observacion { get; set; }
    public string? PreparacionJson { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime ExpiraEn { get; set; }
    public long? DocumentoDestinoId { get; set; }
    public Documento Origen { get; set; } = null!;
    public Documento? Destino { get; set; }
    public ApplicationUser Usuario { get; set; } = null!;
}
