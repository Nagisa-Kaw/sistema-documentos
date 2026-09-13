using SistemaDocumentos.Api.Models.Plantillas;

namespace SistemaDocumentos.Api.Models.Documentos;

public sealed class EmisionDocumento
{
    public long DocumentoId { get; set; }
    public required string Folio { get; set; }
    public required string CodigoValidacion { get; set; }
    public required string TokenQr { get; set; }
    public DateTime EmitidoEn { get; set; }
    public DateTime? VenceEl { get; set; }
    public long PdfRecursoId { get; set; }

    public Documento Documento { get; set; } = null!;
    public Recurso PdfRecurso { get; set; } = null!;
}
