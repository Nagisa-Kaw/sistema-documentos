using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Security;
using SistemaDocumentos.Api.Services.Usuarios;

namespace SistemaDocumentos.Api.Controllers;

[ApiController, Route("api/auditoria"), Authorize(Policy = DocumentAuthorization.CanViewAudit)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuditoriaController(AuditoriaService audit) : ControllerBase
{
    [HttpGet] public Task<AuditoriaPaginaDto> List([FromQuery] AuditoriaFiltro f, CancellationToken ct) => audit.ListAsync(f, ct);
    [HttpGet("opciones")] public Task<object> Options(CancellationToken ct) => audit.OptionsAsync(ct);
    [HttpGet("{fuente}/{id:long}")] public Task<AuditoriaDetalleDto> Detail(string fuente, long id, CancellationToken ct) => audit.DetailAsync(fuente, id, ct);
}
