using SistemaDocumentos.Api.Models.Plantillas;

namespace SistemaDocumentos.Api.Models.Documentos;

public enum EstadoDocumento
{
    Vigente,
    Vencido,
    Cancelado,
    Revocado
}

public sealed class Documento
{
    public long Id { get; set; }
    // Null identifies historical documents pending explicit classification.
    public long? InstitucionId { get; set; }
    public long PublicacionPlantillaId { get; set; }
    public required string CreadoPorUsuarioId { get; set; }
    public EstadoDocumento Estado { get; set; }
    public DateTime CreadoEn { get; set; }

    public PublicacionPlantilla PublicacionPlantilla { get; set; } = null!;
    public ApplicationUser CreadoPorUsuario { get; set; } = null!;
    public ICollection<DocumentoDato> Datos { get; set; } = [];
    public EmisionDocumento Emision { get; set; } = null!;
}
