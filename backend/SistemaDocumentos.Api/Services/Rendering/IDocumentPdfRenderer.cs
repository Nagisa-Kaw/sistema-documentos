using System.Text.Json;

namespace SistemaDocumentos.Api.Services.Rendering;

public sealed record DocumentRenderInput(Guid Operation, string Folio, string ValidationUrl, decimal Width, decimal Height, JsonElement Design);
public sealed record DocumentRenderResult(byte[] Bytes, string Engine, string Version, double DurationMs);
public sealed record RendererStatus(string Engine, string Version, bool Available, int Active, int Waiting, int MaxConcurrency,
    long Completed, long Failed, double AverageMs, double MaximumMs, int PeakConcurrency);

public interface IDocumentPdfRenderer
{
    Task<DocumentRenderResult> RenderAsync(DocumentRenderInput input, CancellationToken ct);
    Task<RendererStatus> CheckAsync(CancellationToken ct);
}

public sealed class RenderingOptions
{
    public int MaxConcurrency { get; set; } = 2;
    public int MaxQueue { get; set; } = 20;
    public int TimeoutSeconds { get; set; } = 30;
    public int QueueTimeoutSeconds { get; set; } = 30;
    // Ruta administrativa opcional; jamás proviene de requests ni JSON de plantillas.
    public string ExecutablePath { get; set; } = "";
    public string[] AllowedFonts { get; set; } = ["Arial", "Times New Roman"];
}
