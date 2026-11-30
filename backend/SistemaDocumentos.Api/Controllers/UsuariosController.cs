using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Security;
using SistemaDocumentos.Api.Services.Usuarios;

namespace SistemaDocumentos.Api.Controllers;

[ApiController, Route("api/usuarios"), Authorize(Policy = DocumentAuthorization.CanManageUsers)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class UsuariosController(UsuariosService users) : ControllerBase
{
    [HttpGet] public Task<PaginaDto<UsuarioAdministrativoDto>> List(string? buscar, string? rol, bool? activo, CancellationToken ct, int pagina = 1, int tamano = 25) => users.ListAsync(buscar, rol, activo, pagina, tamano, ct);
    [HttpGet("instituciones")] public Task<IReadOnlyList<UsuarioInstitucionOpcionDto>> Institutions(CancellationToken ct) => users.InstitutionOptionsAsync(ct);
    [HttpGet("roles")] public IReadOnlyList<string> Roles() => UsuariosService.Roles;
    [HttpGet("{id}")] public Task<UsuarioAdministrativoDto> Get(string id, CancellationToken ct) => users.GetAsync(id, ct);
    [HttpPost] public async Task<IActionResult> Create(CrearUsuarioRequest r, CancellationToken ct) { var result = await users.CreateAsync(r, ct); return Created($"/api/usuarios/{result.Usuario.Id}", result); }
    [HttpPost("{id}/institucion")] public Task<UsuarioAdministrativoDto> Institution(string id, UsuarioInstitucionRequest r, CancellationToken ct) => users.InstitutionAsync(id,r,ct);
    [HttpPost("{id}/estado")] public Task<UsuarioAdministrativoDto> State(string id, UsuarioEstadoRequest r, CancellationToken ct) => users.StateAsync(id, r, ct);
    [HttpPost("{id}/roles")] public Task<UsuarioAdministrativoDto> Role(string id, UsuarioRolRequest r, CancellationToken ct) => users.RoleAsync(id, r, ct);
    [HttpPost("{id}/restablecer-password")] public Task<AccesoTemporalDto> Reset(string id, RestablecerUsuarioRequest r, CancellationToken ct) => users.ResetAsync(id, r, ct);
}
