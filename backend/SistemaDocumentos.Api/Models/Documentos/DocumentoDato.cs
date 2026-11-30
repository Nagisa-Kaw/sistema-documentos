using SistemaDocumentos.Api.Models.Plantillas;

namespace SistemaDocumentos.Api.Models.Documentos;

public sealed class DocumentoDato
{
    public long DocumentoId { get; set; }
    public long VariableId { get; set; }
    public string? Valor { get; set; }

    public Documento Documento { get; set; } = null!;
    public Variable Variable { get; set; } = null!;
}
