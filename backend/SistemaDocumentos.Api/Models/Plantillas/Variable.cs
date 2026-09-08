namespace SistemaDocumentos.Api.Models.Plantillas;

public enum TipoVariable
{
    Texto,
    Numero,
    Fecha,
    Booleano,
    Imagen,
    Firma,
    Qr
}

public sealed class Variable
{
    public long Id { get; set; }
    public required string Clave { get; set; }
    public TipoVariable Tipo { get; set; }
    public string? Descripcion { get; set; }
    public string? ConfiguracionJson { get; set; }

    public ICollection<PlantillaVariable> Plantillas { get; set; } = [];
}
