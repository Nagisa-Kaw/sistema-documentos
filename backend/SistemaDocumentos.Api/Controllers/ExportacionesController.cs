using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SistemaDocumentos.Api.Security;
using SistemaDocumentos.Api.Services.Exportaciones;

namespace SistemaDocumentos.Api.Controllers;

[ApiController, Route("api/documentos")]
[Authorize(Policy=DocumentAuthorization.CanViewDocuments)]
[EnableRateLimiting("exportaciones")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class ExportacionesController(DocumentExportService exports) : ControllerBase
{
    [HttpGet("{id:long}/png")]
    public async Task<IActionResult> Png(long id,CancellationToken ct) => Download(await exports.ImageAsync(id,"png",ct));
    [HttpGet("{id:long}/jpg")]
    public async Task<IActionResult> Jpg(long id,CancellationToken ct) => Download(await exports.ImageAsync(id,"jpg",ct));
    [HttpGet("lotes/{id:guid}/pdf-combinado")]
    [Authorize(Policy=DocumentAuthorization.CanIssueDocuments)]
    public async Task<IActionResult> Combined(Guid id,CancellationToken ct) => Download(await exports.LotAsync(id,"pdf-combinado",ct));
    [HttpGet("lotes/{id:guid}/folios")]
    [Authorize(Policy=DocumentAuthorization.CanIssueDocuments)]
    public async Task<IActionResult> Folios(Guid id,CancellationToken ct) => Download(await exports.LotAsync(id,"folios",ct));
    [HttpGet("lotes/{id:guid}/reporte-excel")]
    [Authorize(Policy=DocumentAuthorization.CanIssueDocuments)]
    public async Task<IActionResult> Excel(Guid id,CancellationToken ct) => Download(await exports.LotAsync(id,"reporte-excel",ct));
    private IActionResult Download(ExportFile file)
    {
        Response.Headers["X-Export-Documents"]=file.Documents.ToString();
        Response.Headers["X-Export-Pages"]=file.Pages.ToString();
        return File(file.Stream,file.Mime,file.Name);
    }
}
