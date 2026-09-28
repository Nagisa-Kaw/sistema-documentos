namespace SistemaDocumentos.Api.Models.Plantillas;

public sealed class TipoDocumento
{
    public long Id { get; set; }
    public required string Codigo { get; set; }
    public long? InstitucionId { get; set; }
    public bool Activo { get; set; } = true;
    public Institucion? Institucion { get; set; }
    public ICollection<TipoDocumentoVersion> Configuraciones { get; set; } = [];

    public ICollection<PlantillaVersion> Versiones { get; set; } = [];
}

public sealed class TipoDocumentoVersion
{
    public long Id { get; set; }
    public long TipoDocumentoId { get; set; }
    public int Numero { get; set; }
    public required string Nombre { get; set; }
    public string? Descripcion { get; set; }
    public required string Prefijo { get; set; }
    public required string Formato { get; set; }
    public DateTime CreadoEn { get; set; }
    public TipoDocumento TipoDocumento { get; set; } = null!;
}
