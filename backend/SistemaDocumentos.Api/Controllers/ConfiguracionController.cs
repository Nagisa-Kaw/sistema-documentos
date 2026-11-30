using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SistemaDocumentos.Api.Operations;
using SistemaDocumentos.Api.Security;
using SistemaDocumentos.Api.Services.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;
using SistemaDocumentos.Hosting;

namespace SistemaDocumentos.Api.Controllers;

[ApiController, Route("api/configuracion"), Authorize(Policy = DocumentAuthorization.AdminOnly)]
public sealed class ConfiguracionController(OperationalReadiness readiness, IWebHostEnvironment env,
    IOptions<DocumentosOptions> documents, IOptions<PlantillasOptions> templates, IOptions<KeyRingOptions> keys,
    SistemaDocumentos.Api.Services.Rendering.IDocumentPdfRenderer renderer, IOptions<LotesOptions> lots) : ControllerBase
{
    [HttpGet("diagnostico")]
    public async Task<IActionResult> Diagnostico(CancellationToken ct)
    {
        var state = await readiness.CheckAsync(ct);
        var rendering = await renderer.CheckAsync(ct);
        return Ok(new { environment = env.EnvironmentName,
            version = typeof(ConfiguracionController).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
                .Cast<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion ?? "unknown",
            state.DatabaseAvailable, state.StorageAvailable, state.KeyRingAvailable, state.PendingMigrations,
            publicBaseUrl = documents.Value.PublicBaseUrl, publicBaseUrlConfigured = true,
            dataProtectionExplicit = !string.IsNullOrWhiteSpace(keys.Value.KeysPath),
            rendering,
            maxPdfBytes = documents.Value.MaxPdfBytes, maxDesignBytes = templates.Value.MaxDesignBytes,
            maxExcelBytes = UploadOptions.ExcelBytes, maxExcelRows = lots.Value.MaxRows, maxImageBytes = UploadOptions.ImageBytes,
            lotes = new { lots.Value.WorkerEnabled, lots.Value.MaxConcurrentRows, lots.Value.MaxConcurrentLots, lots.Value.LeaseSeconds, lots.Value.MaxAttempts, lots.Value.PollSeconds } });
    }
}
