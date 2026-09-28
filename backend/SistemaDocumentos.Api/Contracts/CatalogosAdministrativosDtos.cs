using System.ComponentModel.DataAnnotations;

namespace SistemaDocumentos.Api.Contracts;

public sealed record InstitucionDatosRequest(
    [Required, StringLength(200)] string Nombre, [StringLength(50)] string? Siglas,
    [StringLength(500)] string? Direccion, [EmailAddress, StringLength(254)] string? Correo,
    [StringLength(25)] string? Telefono, int VersionEsperada = 0);
public sealed record CatalogoEstadoRequest(bool Activo);
public sealed record InstitucionVersionDto(long Id, int Numero, string Nombre, string? Siglas,
    string? Direccion, string? Correo, string? Telefono, bool TieneLogo, DateTime CreadoEn);
public sealed record InstitucionAdministrativaDto(long Id, bool Activa, DateTime CreadoEn, IReadOnlyList<InstitucionVersionDto> Versiones);
public sealed record TipoDatosRequest([Required, StringLength(100)] string Nombre, [StringLength(500)] string? Descripcion,
    [Required, StringLength(40)] string Prefijo, [Required, StringLength(100)] string Formato, int VersionEsperada = 0);
public sealed record CrearTipoRequest(long InstitucionId, [Required, StringLength(40)] string Codigo, TipoDatosRequest Datos);
public sealed record TipoVersionDto(long Id, int Numero, string Nombre, string? Descripcion, string Prefijo, string Formato, DateTime CreadoEn);
public sealed record TipoAdministrativoDto(long Id, long? InstitucionId, string Codigo, bool Activo, IReadOnlyList<TipoVersionDto> Versiones);
