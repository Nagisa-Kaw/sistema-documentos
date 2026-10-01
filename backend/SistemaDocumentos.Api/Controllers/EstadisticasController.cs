using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Security;
using SistemaDocumentos.Api.Services.Documentos;

namespace SistemaDocumentos.Api.Controllers;

[ApiController, Route("api/estadisticas"), Authorize(Policy = DocumentAuthorization.CanViewDocuments)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EstadisticasController(DashboardService service) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<ActionResult<DashboardDto>> Dashboard([FromQuery] DashboardFiltro f, CancellationToken ct) =>
        Ok(await service.GetAsync(f, User.IsInRole(DocumentAuthorization.Administrador), ct));
}
