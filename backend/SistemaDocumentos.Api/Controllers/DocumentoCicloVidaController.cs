using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Models.Documentos;
using SistemaDocumentos.Api.Security;
using SistemaDocumentos.Api.Services.Documentos;

namespace SistemaDocumentos.Api.Controllers;

[ApiController, Route("api/documentos/{id:long}"), Authorize(Policy = DocumentAuthorization.CanManageDocumentStatus)]
public sealed class DocumentoCicloVidaController(DocumentoCicloVidaService service) : ControllerBase
{
    [HttpPost("cancelar")] public Task<DocumentoDto> Cancel(long id, CambioEstadoRequest request, CancellationToken ct) => service.ChangeAsync(id, EstadoDocumento.Cancelado, request, ct);
    [HttpPost("revocar")] public Task<DocumentoDto> Revoke(long id, CambioEstadoRequest request, CancellationToken ct) => service.ChangeAsync(id, EstadoDocumento.Revocado, request, ct);
    [HttpGet("reemision/datos")] public Task<ReemisionDatosDto> Source(long id, CancellationToken ct) => service.SourceAsync(id, ct);
    [HttpGet("reemision/{operationId:guid}")] public Task<ReemisionPreparadaDto> Operation(long id, Guid operationId, CancellationToken ct) => service.GetOperationAsync(id, operationId, ct);
    [HttpPost("reemision/preparar")] public Task<ReemisionPreparadaDto> Prepare(long id, ReemisionPrepararRequest request, CancellationToken ct) => service.PrepareAsync(id, request, ct);
    [HttpPost("reemision/confirmar")]
    public async Task<IActionResult> Confirm(long id, ReemisionConfirmarRequest request, CancellationToken ct)
    {
        var result = await service.ConfirmAsync(id, request, ct);
        return Created($"/api/documentos/{result.Id}", result);
    }
}
[ApiController, Route("api/documentos/{id:long}/historial"), Authorize(Policy = DocumentAuthorization.CanViewDocuments)]
public sealed class DocumentoHistorialController(DocumentoCicloVidaService service) : ControllerBase
{
    [HttpGet] public Task<DocumentoHistorialDto> Get(long id, CancellationToken ct) => service.HistoryAsync(id, ct);
}
[ApiController, Route("api/documentos/motivos"), Authorize(Policy = DocumentAuthorization.CanManageDocumentStatus)]
public sealed class DocumentoMotivosController : ControllerBase
{
    [HttpGet] public object Get() => DocumentoEstados.Motivos.Select(x => new { Codigo = x.Key, Nombre = x.Value });
}
