using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Security;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Controllers;

[ApiController, Route("api/instituciones"), Authorize(Policy = DocumentAuthorization.CanManageCatalogs)]
public sealed class InstitucionesController(CatalogosService service) : ControllerBase
{
    [HttpGet] public Task<IReadOnlyList<InstitucionAdministrativaDto>> List(CancellationToken ct) => service.InstitutionsAsync(ct);
    [HttpGet("{id:long}")] public Task<InstitucionAdministrativaDto> Get(long id, CancellationToken ct) => service.InstitutionAsync(id, ct);
    [HttpPost] public async Task<IActionResult> Create(InstitucionDatosRequest request, CancellationToken ct)
    { var value = await service.CreateInstitutionAsync(request, ct); return Created($"/api/instituciones/{value.Id}", value); }
    [HttpGet("{id:long}/versiones")] public async Task<IReadOnlyList<InstitucionVersionDto>> Versions(long id, CancellationToken ct) => (await service.InstitutionAsync(id, ct)).Versiones;
    [HttpPost("{id:long}/versiones")] public Task<InstitucionAdministrativaDto> NewVersion(long id, InstitucionDatosRequest request, CancellationToken ct) => service.NewInstitutionVersionAsync(id, request, ct);
    [HttpPost("{id:long}/estado")] public async Task<IActionResult> State(long id, CatalogoEstadoRequest request, CancellationToken ct)
    { await service.SetInstitutionStateAsync(id, request.Activo, ct); return NoContent(); }
    [HttpPost("{id:long}/logo")]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public Task<InstitucionAdministrativaDto> Logo(long id, [FromForm] IFormFile archivo, [FromForm] int versionEsperada, CancellationToken ct) => service.LogoAsync(id, archivo, versionEsperada, ct);
    [HttpGet("{id:long}/versiones/{numero:int}/logo")]
    public async Task<IActionResult> Image(long id, int numero, CancellationToken ct) => File(await service.ReadLogoAsync(id, numero, ct), "image/png");
}

[ApiController, Route("api/tipos-documento"), Authorize(Policy = DocumentAuthorization.CanManageCatalogs)]
public sealed class TiposDocumentoController(CatalogosService service) : ControllerBase
{
    [HttpGet] public Task<IReadOnlyList<TipoAdministrativoDto>> List(CancellationToken ct) => service.TypesAsync(ct);
    [HttpGet("{id:long}")] public Task<TipoAdministrativoDto> Get(long id, CancellationToken ct) => service.TypeAsync(id, ct);
    [HttpPost] public async Task<IActionResult> Create(CrearTipoRequest request, CancellationToken ct)
    { var value = await service.CreateTypeAsync(request, ct); return Created($"/api/tipos-documento/{value.Id}", value); }
    [HttpGet("{id:long}/versiones")] public async Task<IReadOnlyList<TipoVersionDto>> Versions(long id, CancellationToken ct) => (await service.TypeAsync(id, ct)).Versiones;
    [HttpPost("{id:long}/versiones")] public Task<TipoAdministrativoDto> NewVersion(long id, TipoDatosRequest request, CancellationToken ct) => service.NewTypeVersionAsync(id, request, ct);
    [HttpPost("{id:long}/estado")] public async Task<IActionResult> State(long id, CatalogoEstadoRequest request, CancellationToken ct)
    { await service.SetTypeStateAsync(id, request.Activo, ct); return NoContent(); }
}
