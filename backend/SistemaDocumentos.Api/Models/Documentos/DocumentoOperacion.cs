using SistemaDocumentos.Api.Models;

namespace SistemaDocumentos.Api.Models.Documentos;

public sealed class DocumentoOperacion
{
    public long? InstitucionId { get; set; }
    public Guid Id { get; set; }
    public required string UsuarioId { get; set; }
    public ApplicationUser Usuario { get; set; } = null!;
    public required string PreparacionProtegida { get; set; }
    public required string Huella { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime ExpiraEn { get; set; }
    public string Estado { get; set; } = "Preparada";
    public long? DocumentoId { get; set; }
    public Documento? Documento { get; set; }
}
