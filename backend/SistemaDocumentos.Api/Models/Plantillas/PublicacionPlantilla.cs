namespace SistemaDocumentos.Api.Models.Plantillas;

public sealed class PublicacionPlantilla
{
    public long TipoDocumentoVersionId { get; set; }
    public TipoDocumentoVersion TipoDocumentoVersion { get; set; } = null!;
    public long Id { get; set; }
    public long PlantillaVersionId { get; set; }
    public required string PublicadoPorUsuarioId { get; set; }
    public DateTime PublicadaEn { get; set; }
    public bool Activa { get; set; }

    public PlantillaVersion PlantillaVersion { get; set; } = null!;
    public ApplicationUser PublicadoPorUsuario { get; set; } = null!;
}
