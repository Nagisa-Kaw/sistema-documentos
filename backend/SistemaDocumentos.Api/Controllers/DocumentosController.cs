using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Services.Documentos;
using SistemaDocumentos.Api.Security;

namespace SistemaDocumentos.Api.Controllers;

[ApiController]
[Route("api/documentos")]
[Authorize(Policy = DocumentAuthorization.CanViewDocuments)]
public sealed class DocumentosController(DocumentosService service, ConsultaDocumentalService search,
    Microsoft.Extensions.Options.IOptions<DocumentosOptions> options) : ControllerBase
{
    [HttpGet("buscar")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<DocumentoBusquedaPaginaDto>> Search([FromQuery] DocumentoBusquedaFiltro f, CancellationToken ct) =>
        Ok(await search.SearchAsync(f, ct));

    [HttpGet("{id:long}/validacion")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> OpenValidation(long id, CancellationToken ct) =>
        Redirect(await search.ValidationUrlAsync(id, options.Value.PublicBaseUrl, ct));

    [HttpGet("publicaciones")]
    public async Task<ActionResult<IReadOnlyList<PublicacionGeneracionDto>>> GetPublications(CancellationToken cancellationToken) =>
        Ok(await service.GetPublicationsAsync(cancellationToken));

    [HttpPost("preparar")]
    [Authorize(Policy = DocumentAuthorization.CanIssueDocuments)]
    public async Task<ActionResult<DocumentoPreparadoDto>> Prepare(PrepararDocumentoRequest request, CancellationToken cancellationToken) =>
        Ok(await service.PrepareAsync(request, cancellationToken));

    [HttpPost("generar")]
    [Authorize(Policy = DocumentAuthorization.CanIssueDocuments)]
    public async Task<ActionResult<DocumentoDto>> Generate(GenerarDocumentoRequest request, CancellationToken cancellationToken)
    {
        var document = await service.GenerateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = document.Id }, document);
    }

    [HttpPost("operaciones/{id:guid}/reconciliar")]
    [Authorize(Policy = DocumentAuthorization.CanIssueDocuments)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<DocumentoOperacionDto>> Reconcile(Guid id, CancellationToken ct) =>
        Ok(await service.ReconcileAsync(id, ct));

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DocumentoDto>>> GetAll(
        [FromQuery] string? buscar,
        [FromQuery] string? estado,
        CancellationToken cancellationToken) =>
        Ok(await service.GetAllAsync(buscar, estado, cancellationToken));

    [HttpGet("{id:long}")]
    public async Task<ActionResult<DocumentoDto>> GetById(long id, CancellationToken cancellationToken) =>
        Ok(await service.GetAsync(id, includeData: true, cancellationToken));

    [HttpPost("{id:long}/usar-como-base")]
    [Authorize(Policy = DocumentAuthorization.CanIssueDocuments)]
    public async Task<ActionResult<DocumentoBaseDto>> UseAsBase(long id, CancellationToken ct) =>
        Ok(await service.UseAsBaseAsync(id, ct));

    [HttpGet("{id:long}/datos")]
    public async Task<ActionResult<IReadOnlyList<DocumentoDatoDto>>> GetData(long id, CancellationToken cancellationToken) =>
        Ok(await service.GetDataAsync(id, cancellationToken));

    [HttpGet("{id:long}/pdf")]
    public async Task<IActionResult> GetPdf(long id, CancellationToken cancellationToken)
    {
        var pdf = await service.GetPdfAsync(id, cancellationToken);
        return PhysicalFile(pdf.Ruta, pdf.Mime, pdf.Nombre, enableRangeProcessing: true);
    }
}
