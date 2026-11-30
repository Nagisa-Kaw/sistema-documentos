namespace SistemaDocumentos.Api.Models.Plantillas;

public sealed class Recurso
{
    public long Id { get; set; }
    public required string NombreOriginal { get; set; }
    public required string Uri { get; set; }
    public required string Mime { get; set; }
    public long Bytes { get; set; }
    public required string Sha256 { get; set; }
    public DateTime CreadoEn { get; set; }
}
