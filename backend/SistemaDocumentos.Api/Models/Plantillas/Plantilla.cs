namespace SistemaDocumentos.Api.Models.Plantillas;

public sealed class Plantilla
{
    public long Id { get; set; }
    public required string Nombre { get; set; }
    public string? Descripcion { get; set; }
    public required string CreadoPorUsuarioId { get; set; }
    public DateTime CreadoEn { get; set; }

    public ApplicationUser CreadoPorUsuario { get; set; } = null!;
    public ICollection<PlantillaVersion> Versiones { get; set; } = [];
}
