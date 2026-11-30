namespace SistemaDocumentos.Api.Services.Documentos;

public sealed class DocumentosOptions
{
    public const string SectionName = "Documentos";

    public long MaxPdfBytes { get; set; } = SistemaDocumentos.Hosting.UploadOptions.PdfBytes;
    public string PublicBaseUrl { get; set; } = "";
    public int PreparacionMinutos { get; set; } = 10;
}
