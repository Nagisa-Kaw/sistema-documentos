namespace SistemaDocumentos.Api.Models.Plantillas;

public sealed class TipoDocumento
{
    public long Id { get; set; }
    public required string Codigo { get; set; }
    public required string Nombre { get; set; }
    public string? Descripcion { get; set; }

    public ICollection<PlantillaVersion> Versiones { get; set; } = [];
}
