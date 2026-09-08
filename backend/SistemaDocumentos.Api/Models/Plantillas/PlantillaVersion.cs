namespace SistemaDocumentos.Api.Models.Plantillas;

public sealed class PlantillaVersion
{
    public long Id { get; set; }
    public long PlantillaId { get; set; }
    public int Numero { get; set; }
    public long TipoDocumentoId { get; set; }
    public long InstitucionVersionId { get; set; }
    public long DisenoRecursoId { get; set; }
    public decimal AnchoPt { get; set; }
    public decimal AltoPt { get; set; }
    public required string CreadoPorUsuarioId { get; set; }
    public DateTime CreadoEn { get; set; }
    public string? NotasCambio { get; set; }

    public Plantilla Plantilla { get; set; } = null!;
    public TipoDocumento TipoDocumento { get; set; } = null!;
    public InstitucionVersion InstitucionVersion { get; set; } = null!;
    public Recurso DisenoRecurso { get; set; } = null!;
    public ApplicationUser CreadoPorUsuario { get; set; } = null!;
    public ICollection<PlantillaVariable> Variables { get; set; } = [];
    public PublicacionPlantilla? Publicacion { get; set; }
}
