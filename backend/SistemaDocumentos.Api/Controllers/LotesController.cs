using System.IO.Compression;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Security;
using SistemaDocumentos.Api.Services.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Controllers;

[ApiController]
[Route("api/documentos/lotes")]
[Authorize(Policy = DocumentAuthorization.CanIssueDocuments)]
public sealed class LotesController(LotesService service, ExcelImportStore imports,
    CurrentUserAccessor currentUser, DocumentosService documents) : ControllerBase
{
    [HttpPost("importaciones")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ExcelImportacion> Upload(IFormFile archivo, CancellationToken ct)
    {
        if (archivo.Length == 0 || archivo.Length > ExcelImportStore.MaxBytes)
            throw PlantillasApiException.BadRequest("Selecciona un Excel .xlsx de hasta 5 MB.");
        var user = await currentUser.GetRequiredUserIdAsync(ct);
        using var stream = new MemoryStream();
        await archivo.CopyToAsync(stream, ct);
        stream.Position = 0;
        return imports.Add(user, stream, archivo.FileName);
    }

    [HttpDelete("importaciones/{id:guid}")]
    public async Task<IActionResult> DeleteImport(Guid id, CancellationToken ct)
    { imports.Remove(id, await currentUser.GetRequiredUserIdAsync(ct)); return NoContent(); }

    [HttpPost("preview")]
    public Task<LotePreview> Preview(LoteMapeoRequest request, CancellationToken ct) => service.PreviewAsync(request, ct);

    [HttpPost]
    public Task<LoteDto> Create(LoteCrearRequest request, CancellationToken ct) => service.CreateAsync(request, ct);

    [HttpGet]
    public Task<IReadOnlyList<LoteDto>> List(CancellationToken ct) => service.ListAsync(ct);

    [HttpGet("{id:guid}")]
    public Task<LoteDto> Get(Guid id, CancellationToken ct) => service.GetAsync(id, ct);

    [HttpPost("{id:guid}/filas/{fila:int}/preparar")]
    public Task<LotePreparacionDto> Prepare(Guid id, int fila, CancellationToken ct) => service.PrepareRowAsync(id, fila, ct);

    [HttpPost("{id:guid}/filas/{fila:int}/confirmar")]
    [RequestSizeLimit(36 * 1024 * 1024)]
    public Task<DocumentoDto> Confirm(Guid id, int fila, LoteConfirmarFilaRequest request, CancellationToken ct) => service.ConfirmRowAsync(id, fila, request, ct);

    [HttpPost("{id:guid}/filas/{fila:int}/fallar")]
    public Task<LoteDto> Fail(Guid id, int fila, CancellationToken ct) => service.FailRowAsync(id, fila, ct);

    [HttpPost("{id:guid}/reintentar")]
    public Task<LoteDto> Retry(Guid id, CancellationToken ct) => service.RetryAsync(id, ct);

    [HttpGet("{id:guid}/pdfs.zip")]
    public async Task<IActionResult> Zip(Guid id, CancellationToken ct)
    {
        var lot = await service.ReadOwnedAsync(id, ct);
        var files = new List<PdfExistente>();
        foreach (var row in lot.Detalles.Where(x => x.DocumentoId.HasValue))
            files.Add(await documents.GetPdfAsync(row.DocumentoId!.Value, ct));
        if (files.Count == 0) throw PlantillasApiException.Conflict("El lote todavía no tiene PDF confirmados.");
        if (files.Sum(x => new FileInfo(x.Ruta).Length) > 100L * 1024 * 1024)
            throw PlantillasApiException.BadRequest("La descarga conjunta supera 100 MB; descarga los PDF individualmente.");
        var output = new MemoryStream();
        try
        {
            using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
                foreach (var file in files)
                {
                    var entry = archive.CreateEntry(Path.GetFileName(file.Nombre), CompressionLevel.Fastest);
                    await using var target = entry.Open();
                    await using var source = System.IO.File.OpenRead(file.Ruta);
                    await source.CopyToAsync(target, ct);
                }
            output.Position = 0;
            return File(output, "application/zip", $"lote-{id}.zip");
        }
        catch { output.Dispose(); throw; }
    }
}
