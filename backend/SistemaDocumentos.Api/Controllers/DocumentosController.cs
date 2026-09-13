using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Services.Documentos;

namespace SistemaDocumentos.Api.Controllers;

[ApiController]
[Route("api/documentos")]
public sealed class DocumentosController(DocumentosService service) : ControllerBase
{
    [HttpGet("publicaciones")]
    public async Task<ActionResult<IReadOnlyList<PublicacionGeneracionDto>>> GetPublications(CancellationToken cancellationToken) =>
        Ok(await service.GetPublicationsAsync(cancellationToken));

    [HttpPost("preparar")]
    public async Task<ActionResult<DocumentoPreparadoDto>> Prepare(PrepararDocumentoRequest request, CancellationToken cancellationToken) =>
        Ok(await service.PrepareAsync(request, cancellationToken));

    [HttpPost("generar")]
    public async Task<ActionResult<DocumentoDto>> Generate(GenerarDocumentoRequest request, CancellationToken cancellationToken)
    {
        var document = await service.GenerateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = document.Id }, document);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DocumentoDto>>> GetAll(
        [FromQuery] string? buscar,
        [FromQuery] string? estado,
        CancellationToken cancellationToken) =>
        Ok(await service.GetAllAsync(buscar, estado, cancellationToken));

    [HttpGet("{id:long}")]
    public async Task<ActionResult<DocumentoDto>> GetById(long id, CancellationToken cancellationToken) =>
        Ok(await service.GetAsync(id, includeData: true, cancellationToken));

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
