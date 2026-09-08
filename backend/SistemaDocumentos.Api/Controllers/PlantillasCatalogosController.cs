using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Controllers;

[ApiController]
[Route("api/catalogos")]
public sealed class PlantillasCatalogosController(PlantillasService service) : ControllerBase
{
    [HttpGet("variables")]
    public async Task<ActionResult<IReadOnlyCollection<VariableDto>>> Variables(CancellationToken cancellationToken) =>
        Ok(await service.ListVariableCatalogAsync(cancellationToken));

    [HttpGet("tipos-documento")]
    public async Task<ActionResult<IReadOnlyCollection<CatalogoDto>>> DocumentTypes(CancellationToken cancellationToken) =>
        Ok(await service.ListDocumentTypesAsync(cancellationToken));

    [HttpGet("instituciones-versiones")]
    public async Task<ActionResult<IReadOnlyCollection<CatalogoDto>>> InstitutionVersions(CancellationToken cancellationToken) =>
        Ok(await service.ListInstitutionVersionsAsync(cancellationToken));
}
