using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Services.Documentos;

namespace SistemaDocumentos.Api.Controllers;

[ApiController]
[Route("api/validacion")]
[AllowAnonymous]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[EnableRateLimiting("validacion-publica")]
public sealed class ValidacionDocumentosController(ValidacionDocumentosService service) : ControllerBase
{
    [HttpGet("documentos/{token}")]
    [ProducesResponseType<ValidacionDocumentoDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ValidacionDocumentoDto>> ConsultarToken(string token, CancellationToken cancellationToken) =>
        Ok(await service.ConsultarAsync(token, true, HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString(), cancellationToken));

    [HttpGet("codigos/{codigo}")]
    [ProducesResponseType<ValidacionDocumentoDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ValidacionDocumentoDto>> ConsultarCodigo(string codigo, CancellationToken cancellationToken) =>
        Ok(await service.ConsultarAsync(codigo, false, HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString(), cancellationToken));
}
