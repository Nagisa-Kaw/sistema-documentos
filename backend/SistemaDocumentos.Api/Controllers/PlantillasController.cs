using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Services.Plantillas;
using SistemaDocumentos.Api.Security;

namespace SistemaDocumentos.Api.Controllers;

[ApiController]
[Route("api/plantillas")]
[Authorize(Policy = DocumentAuthorization.CanViewTemplates)]
public sealed class PlantillasController(PlantillasService service, PlantillaEvolutionService evolution) : ControllerBase
{
    [HttpPost("{id:long}/versiones/{numero:int}/clonar")]
    [Authorize(Policy = DocumentAuthorization.CanManageTemplates)]
    public async Task<ActionResult<PlantillaVersionDto>> Clone(long id, int numero, ClonarPlantillaRequest request, CancellationToken ct)
    {
        var created = await evolution.CloneAsync(id, numero, request, ct);
        return CreatedAtAction(nameof(GetVersion), new { id = created.PlantillaId, numero = created.Numero }, created);
    }

    [HttpPost("{id:long}/versiones/{numero:int}/restaurar")]
    [Authorize(Policy = DocumentAuthorization.CanManageTemplates)]
    public async Task<ActionResult<PlantillaVersionDto>> Restore(long id, int numero, RestaurarVersionRequest request, CancellationToken ct)
    {
        var created = await evolution.RestoreAsync(id, numero, request, ct);
        return CreatedAtAction(nameof(GetVersion), new { id, numero = created.Numero }, created);
    }
    [HttpPost("preview-oficio")]
    [Authorize(Policy = DocumentAuthorization.CanManageTemplates)]
    public async Task<ActionResult<JsonElement>> PreviewOficio(PreviewOficioRequest request, CancellationToken ct) =>
        Ok(await service.PreviewOficioAsync(request, ct));

    [HttpGet]
    [ProducesResponseType<IReadOnlyCollection<PlantillaResumenDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyCollection<PlantillaResumenDto>>> List(CancellationToken cancellationToken) =>
        Ok(await service.ListAsync(cancellationToken));

    [HttpPost]
    [Authorize(Policy = DocumentAuthorization.CanManageTemplates)]
    [ProducesResponseType<PlantillaDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PlantillaDto>> Create(CrearPlantillaRequest request, CancellationToken cancellationToken)
    {
        var created = await service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpGet("{id:long}")]
    [ProducesResponseType<PlantillaDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantillaDto>> Get(long id, CancellationToken cancellationToken) =>
        Ok(await service.GetAsync(id, cancellationToken));

    [HttpGet("{id:long}/versiones")]
    public async Task<ActionResult<IReadOnlyCollection<PlantillaVersionResumenDto>>> ListVersions(long id, CancellationToken cancellationToken) =>
        Ok(await service.ListVersionsAsync(id, cancellationToken));

    [HttpPost("{id:long}/versiones")]
    [Authorize(Policy = DocumentAuthorization.CanManageTemplates)]
    [ProducesResponseType<PlantillaVersionDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlantillaVersionDto>> CreateVersion(long id, CrearVersionPlantillaRequest request, CancellationToken cancellationToken)
    {
        var created = await service.CreateVersionAsync(id, request, cancellationToken);
        return CreatedAtAction(nameof(GetVersion), new { id, numero = created.Numero }, created);
    }

    [HttpGet("{id:long}/versiones/{numero:int}")]
    public async Task<ActionResult<PlantillaVersionDto>> GetVersion(long id, int numero, CancellationToken cancellationToken) =>
        Ok(await service.GetVersionAsync(id, numero, cancellationToken));

    [HttpGet("{id:long}/versiones/{numero:int}/diseno")]
    [Produces("application/json")]
    public async Task<IActionResult> LoadDesign(long id, int numero, CancellationToken cancellationToken)
    {
        var design = await service.LoadDesignAsync(id, numero, cancellationToken);
        return Content(JsonSerializer.Serialize(design), "application/json");
    }

    [HttpPut("{id:long}/versiones/{numero:int}/diseno")]
    [Authorize(Policy = DocumentAuthorization.CanManageTemplates)]
    [ProducesResponseType<PlantillaVersionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlantillaVersionDto>> SaveDesign(long id, int numero, GuardarDisenoRequest request, CancellationToken cancellationToken) =>
        Ok(await service.SaveDesignAsync(id, numero, request.Diseno, cancellationToken));

    [HttpGet("{id:long}/versiones/{numero:int}/variables")]
    public async Task<ActionResult<IReadOnlyCollection<VariablePlantillaDto>>> ListVariables(long id, int numero, CancellationToken cancellationToken) =>
        Ok(await service.ListVariablesAsync(id, numero, cancellationToken));

    [HttpPut("{id:long}/versiones/{numero:int}/variables")]
    [Authorize(Policy = DocumentAuthorization.CanManageTemplates)]
    [ProducesResponseType<IReadOnlyCollection<VariablePlantillaDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IReadOnlyCollection<VariablePlantillaDto>>> AssociateVariables(long id, int numero, AsociarVariablesRequest request, CancellationToken cancellationToken) =>
        Ok(await service.AssociateVariablesAsync(id, numero, request, cancellationToken));

    [HttpPost("{id:long}/versiones/{numero:int}/publicar")]
    [Authorize(Policy = DocumentAuthorization.CanManageTemplates)]
    [ProducesResponseType<PublicacionPlantillaDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PublicacionPlantillaDto>> Publish(long id, int numero, CancellationToken cancellationToken)
    {
        var publication = await service.PublishAsync(id, numero, cancellationToken);
        return Created($"/api/plantillas/{id}/versiones/{numero}", publication);
    }
}
