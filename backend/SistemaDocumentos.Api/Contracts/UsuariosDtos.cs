using System.ComponentModel.DataAnnotations;

namespace SistemaDocumentos.Api.Contracts;

public sealed record UsuarioAdministrativoDto(string Id, string Email, IReadOnlyList<string> Roles, bool Activo,
    bool DebeCambiarPassword, DateTime? CreadoEnUtc, DateTime? UltimoAccesoUtc, DateTimeOffset? BloqueadoHasta,
    bool CuentaTecnica, string Version, long? InstitucionId = null, bool AccesoGlobalInstitucional = false);
public sealed record PaginaDto<T>(IReadOnlyList<T> Items, int Total, int Pagina, int Tamano);
public sealed record CrearUsuarioRequest([Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(30)] string Rol, bool Activo = true, long? InstitucionId = null, bool AccesoGlobalInstitucional = false, bool ConfirmarAccesoGlobal = false);
public sealed record UsuarioEstadoRequest([Required, StringLength(2048)] string Version, bool Activo, bool Confirmado);
public sealed record UsuarioRolRequest([Required, StringLength(2048)] string Version, [Required, StringLength(30)] string Rol, bool Confirmado);
public sealed record RestablecerUsuarioRequest([Required, StringLength(2048)] string Version, bool Confirmado);
public sealed record AccesoTemporalDto(UsuarioAdministrativoDto Usuario, string PasswordTemporal);
public sealed record CambiarPasswordRequest([Required, StringLength(256)] string Actual,
    [Required, StringLength(256, MinimumLength = 12)] string Nueva,
    [Required, StringLength(256)] string Confirmacion);

public sealed record UsuarioInstitucionRequest([Required, StringLength(2048)] string Version, long? InstitucionId, bool AccesoGlobalInstitucional, bool Confirmado);

public sealed record UsuarioInstitucionOpcionDto(long Id, string Nombre, bool Activa);
