using SistemaDocumentos.Api.Models.Plantillas;

namespace SistemaDocumentos.Api.Models.Documentos;

public sealed class FolioSecuencia
{
    public long TipoDocumentoId { get; set; }
    public int Anio { get; set; }
    public long UltimoNumero { get; set; }

    public TipoDocumento TipoDocumento { get; set; } = null!;
}
