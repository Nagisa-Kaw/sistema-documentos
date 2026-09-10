namespace SistemaDocumentos.Api.Services.Documentos;

public sealed class DocumentosOptions
{
    public const string SectionName = "Documentos";

    public string StoragePath { get; set; } = "App_Data/recursos";
    public long MaxPdfBytes { get; set; } = 25 * 1024 * 1024;
    public string PublicBaseUrl { get; set; } = "http://localhost:5161";
    public int PreparacionMinutos { get; set; } = 10;
}
