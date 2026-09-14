using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Services.Plantillas;
using SistemaDocumentos.Api.Security;

namespace SistemaDocumentos.Api.Controllers;

[ApiController]
[Route("api/catalogos")]
[Authorize(Policy = DocumentAuthorization.CanViewTemplates)]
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
