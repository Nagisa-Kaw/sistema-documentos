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
    CurrentUserAccessor currentUser, DocumentosService documents, SistemaDocumentos.Api.Operations.ResourceStorage storage) : ControllerBase
{
    [HttpPost("importaciones")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ExcelImportacion> Upload(IFormFile archivo, CancellationToken ct)
    {
        if (archivo.Length == 0 || archivo.Length > ExcelImportStore.MaxBytes)
            throw PlantillasApiException.BadRequest("Selecciona un Excel .xlsx o .xls de hasta 5 MB.");
        var user = await currentUser.GetRequiredUserIdAsync(ct);
        using var stream = new MemoryStream();
        await archivo.CopyToAsync(stream, ct);
        stream.Position = 0;
        var data = imports.Add(user, stream, archivo.FileName);
        return data with { Hojas = data.Hojas.Select(x => x with { Filas = x.Filas.Take(25).ToArray() }).ToArray() };
    }

    [HttpDelete("importaciones/{id:guid}")]
    public async Task<IActionResult> DeleteImport(Guid id, CancellationToken ct)
    { imports.Remove(id, await currentUser.GetRequiredUserIdAsync(ct)); return NoContent(); }

    [HttpPost("preview")]
    public async Task<LotePreview> Preview(LoteMapeoRequest request, CancellationToken ct, [FromQuery] int pagina = 1)
    {
        var result = await service.PreviewAsync(request, ct);
        return result with { Filas = result.Filas.Skip((Math.Clamp(pagina, 1, 400) - 1) * 25).Take(25).ToArray() };
    }

    [HttpPost]
    public Task<LoteDto> Create(LoteCrearRequest request, CancellationToken ct) => service.CreateAsync(request, ct);

    [HttpPost("preview-documento")]
    public async Task<DocumentoPreparadoDto> PreviewDocument(LoteMapeoRequest request, [FromQuery] int fila, CancellationToken ct)
    {
        var preview = await service.PreviewAsync(request, ct);
        var row = preview.Filas.FirstOrDefault(x => x.Fila == fila) ?? throw PlantillasApiException.BadRequest("Selecciona una fila del archivo.");
        if (row.Errores.Count != 0) throw PlantillasApiException.BadRequest("Corrige los errores de la fila antes de la vista previa.");
        return await documents.PreviewValuesAsync(request.PublicacionPlantillaId, row.Valores, ct);
    }

    [HttpGet]
    public Task<IReadOnlyList<LoteDto>> List(CancellationToken ct) => service.ListAsync(ct);

    [HttpGet("{id:guid}")]
    [HttpGet("{id:guid}/estado")]
    public Task<LoteDto> Get(Guid id, CancellationToken ct, [FromQuery] int pagina = 1) => service.GetAsync(id, ct, pagina);

    [HttpPost("{id:guid}/filas/{fila:int}/preparar")]
    public IActionResult Prepare(Guid id, int fila) => StatusCode(410, new { detail = "La generación por fila del cliente fue retirada. Inicia el lote para procesamiento background." });

    [HttpPost("{id:guid}/filas/{fila:int}/confirmar")]
    [RequestSizeLimit(36 * 1024 * 1024)]
    public IActionResult Confirm(Guid id, int fila, LoteConfirmarFilaRequest request) => StatusCode(410, new { detail = "Solo el worker confirma filas del lote." });

    [HttpPost("{id:guid}/filas/{fila:int}/fallar")]
    public IActionResult Fail(Guid id, int fila) => StatusCode(410, new { detail = "El estado operativo de filas pertenece al worker." });

    [HttpPost("{id:guid}/reintentar")]
    public Task<LoteDto> Retry(Guid id, CancellationToken ct) => service.ControlAsync(id, "reintentar", ct);

    [HttpPost("{id:guid}/iniciar")]
    public Task<LoteDto> Start(Guid id, CancellationToken ct) => service.ControlAsync(id, "iniciar", ct);
    [HttpPost("{id:guid}/pausar")]
    public Task<LoteDto> Pause(Guid id, CancellationToken ct) => service.ControlAsync(id, "pausar", ct);
    [HttpPost("{id:guid}/reanudar")]
    public Task<LoteDto> Resume(Guid id, CancellationToken ct) => service.ControlAsync(id, "reanudar", ct);
    [HttpPost("{id:guid}/cancelar")]
    public Task<LoteDto> Cancel(Guid id, CancellationToken ct) => service.ControlAsync(id, "cancelar", ct);

    [HttpGet("{id:guid}/pdfs.zip")]
    public async Task<IActionResult> Zip(Guid id, CancellationToken ct)
    {
        var lot = await service.ReadOwnedAsync(id, ct);
        if (lot.Estado is "Preparado" or "Procesando" or "Pausado" || lot.Detalles.Any(x => x.Estado == "Procesando"))
            throw PlantillasApiException.Conflict("Espera a que termine el lote. El ZIP incluye solo documentos confirmados; los errores se muestran en resultados.");
        var files = new List<PdfExistente>();
        foreach (var row in lot.Detalles.Where(x => x.DocumentoId.HasValue))
            files.Add(await documents.GetPdfAsync(row.DocumentoId!.Value, ct));
        if (files.Count == 0) throw PlantillasApiException.Conflict("El lote todavía no tiene PDF confirmados.");
        if (files.Sum(x => new FileInfo(x.Ruta).Length) > 1024L * 1024 * 1024)
            throw PlantillasApiException.BadRequest("La descarga conjunta supera 1 GB; descarga los PDF individualmente.");
        var directory = Path.Combine(storage.RootPath, ".temporary", "lotes"); Directory.CreateDirectory(directory);
        var output = new FileStream(Path.Combine(directory, Guid.NewGuid().ToString("N") + ".zip"), FileMode.CreateNew,
            FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.Asynchronous | FileOptions.DeleteOnClose | FileOptions.SequentialScan);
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
