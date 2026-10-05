using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Security;
using SistemaDocumentos.Api.Services.Firmantes;

namespace SistemaDocumentos.Api.Controllers;

[ApiController, Route("api/firmantes"), Authorize(Policy = DocumentAuthorization.CanManageSigners)]
public sealed class FirmantesController(FirmantesService service, SistemaDocumentos.Api.Services.Plantillas.PlantillaEvolutionService evolution) : ControllerBase
{
    [HttpPost("cambio-masivo/preview"), Authorize(Policy = DocumentAuthorization.AdminOnly)]
    public Task<CambioFirmantePreview> PreviewChanges(CambioFirmanteFiltro request, CancellationToken ct) => evolution.PreviewAsync(request, ct);
    [HttpPost("cambio-masivo"), Authorize(Policy = DocumentAuthorization.AdminOnly)]
    public Task<IReadOnlyList<CambioFirmanteResultado>> ChangeTemplates(CambioFirmanteRequest request, CancellationToken ct) => evolution.ReplaceAsync(request, ct);
    [HttpGet] public Task<IReadOnlyList<FirmanteDto>> List(CancellationToken ct) => service.ListAsync(ct);
    [HttpGet("{id:long}")] public Task<FirmanteDto> Get(long id, CancellationToken ct) => service.GetAsync(id, ct);
    [HttpGet("{id:long}/historial")] public Task<IReadOnlyList<FirmanteDto>> History(long id, CancellationToken ct) => service.HistoryAsync(id, ct);
    [HttpPost] public Task<FirmanteDto> Create(FirmanteCrearRequest request, CancellationToken ct) => service.CreateAsync(request, null, ct);
    [HttpPost("{id:long}/versiones")] public Task<FirmanteDto> Version(long id, FirmanteCrearRequest request, CancellationToken ct) => service.CreateAsync(request, id, ct);
    [HttpPut("{id:long}/estado")] public Task<FirmanteDto> State(long id, FirmanteEstadoRequest request, CancellationToken ct) => service.SetActiveAsync(id, request.Activo, ct);
    [HttpPost("{id:long}/reemplazar")] public async Task<IActionResult> Replace(long id, ReemplazarFirmanteRequest request, CancellationToken ct)
    { await service.ReplaceAsync(id, request, ct); return NoContent(); }
    [HttpPost("{id:long}/firmas"), RequestSizeLimit(5 * 1024 * 1024)]
    public Task<FirmaDto> Upload(long id, IFormFile archivo, IFormFile? sello, CancellationToken ct) => service.UploadAsync(id, archivo, sello, ct);
    [HttpGet("firmas/{id:long}/imagen")]
    public async Task<IActionResult> Image(long id, [FromQuery] bool sello, CancellationToken ct)
    {
        var image = await service.ReadImageAsync(id, sello, ct);
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(image.Bytes, image.Mime);
    }
}

[ApiController, Route("api/firmantes/opciones"), Authorize(Policy = DocumentAuthorization.CanSelectSigners)]
public sealed class FirmantesOpcionesController(FirmantesService service) : ControllerBase
{
    [HttpGet] public Task<IReadOnlyList<FirmanteOpcionDto>> Get(CancellationToken ct) => service.OptionsAsync(ct);
}

[ApiController, Route("api/documentos/{id:long}/firmas"), Authorize(Policy = DocumentAuthorization.CanViewDocuments)]
public sealed class DocumentoFirmasController(FirmantesService service) : ControllerBase
{
    [HttpGet] public Task<IReadOnlyList<DocumentoFirmaDto>> Get(long id, CancellationToken ct) => service.DocumentSignaturesAsync(id, ct);
}
