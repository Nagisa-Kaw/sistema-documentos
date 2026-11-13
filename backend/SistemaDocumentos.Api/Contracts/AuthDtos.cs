using System.ComponentModel.DataAnnotations;

namespace SistemaDocumentos.Api.Contracts;

public sealed record LoginRequest(
    [param: Required, EmailAddress] string Email,
    [param: Required] string Password);

public sealed record UsuarioActualDto(string Email, IReadOnlyList<string> Roles, bool DebeCambiarPassword = false, string? Id = null,
    long? InstitucionId = null, bool? AccesoGlobalInstitucional = null);
