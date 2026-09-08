namespace SistemaDocumentos.Api.Models.Plantillas;

public sealed class InstitucionVersion
{
    public long Id { get; set; }
    public long InstitucionId { get; set; }
    public int Numero { get; set; }
    public required string Nombre { get; set; }
    public string? Siglas { get; set; }
    public string? Direccion { get; set; }
    public string? Correo { get; set; }
    public string? Telefono { get; set; }
    public long? LogoRecursoId { get; set; }
    public DateTime CreadoEn { get; set; }

    public Institucion Institucion { get; set; } = null!;
    public Recurso? LogoRecurso { get; set; }
    public ICollection<PlantillaVersion> Plantillas { get; set; } = [];
}
