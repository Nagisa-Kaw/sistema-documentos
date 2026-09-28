namespace SistemaDocumentos.Api.Models.Plantillas;

public sealed class Institucion
{
    public long Id { get; set; }
    public DateTime CreadoEn { get; set; }
    public bool Activa { get; set; } = true;

    public ICollection<InstitucionVersion> Versiones { get; set; } = [];
}
