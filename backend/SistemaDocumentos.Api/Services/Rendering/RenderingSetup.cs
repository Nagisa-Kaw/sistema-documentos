using SistemaDocumentos.Hosting;

namespace SistemaDocumentos.Api.Services.Rendering;

public static class RenderingSetup
{
    public static void AddDocumentRendering(this WebApplicationBuilder builder)
    {
        var o = builder.Configuration.GetSection("Rendering").Get<RenderingOptions>() ?? new();
        HostingSetup.Require(o.MaxConcurrency is >= 1 and <= 8 && o.MaxQueue is >= 1 and <= 100 && o.TimeoutSeconds is >= 1 and <= 120 && o.QueueTimeoutSeconds is >= 1 and <= 120, "Rendering:límites");
        HostingSetup.Require(o.AllowedFonts.Length is >= 1 and <= 32 && o.AllowedFonts.All(x => x.Length is >= 1 and <= 80 && x.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-')), "Rendering:AllowedFonts");
        HostingSetup.Require(string.IsNullOrEmpty(o.ExecutablePath) || Path.IsPathFullyQualified(o.ExecutablePath), "Rendering:ExecutablePath");
        builder.Services.Configure<RenderingOptions>(builder.Configuration.GetSection("Rendering"));
        builder.Services.AddSingleton<ChromiumDocumentPdfRenderer>();
        builder.Services.AddSingleton<IDocumentPdfRenderer>(p => p.GetRequiredService<ChromiumDocumentPdfRenderer>());
        builder.Services.AddHostedService(p => p.GetRequiredService<ChromiumDocumentPdfRenderer>());
    }
}
