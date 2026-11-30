using System.ComponentModel.DataAnnotations;

namespace SistemaDocumentos.Api.Contracts;

public sealed record FirmanteCrearRequest(
    [Required, MaxLength(200)] string Nombre,
    [MaxLength(100)] string? ApellidoPaterno,
    [MaxLength(100)] string? ApellidoMaterno,
    [MaxLength(50)] string? Tratamiento,
    [Range(1, long.MaxValue)] long InstitucionVersionId,
    [Required, MaxLength(150)] string Cargo,
    DateOnly Inicio, DateOnly? Fin);
public sealed record FirmanteEstadoRequest(bool Activo);
public sealed record ReemplazarFirmanteRequest(long NuevoFirmanteId, DateOnly Fecha);
public sealed record FirmaDto(long Id, int Numero, DateTime CreadoEn, bool TieneSello);
public sealed record FirmanteDto(long Id, long PersonaId, int PersonaVersion, string Nombre,
    string? ApellidoPaterno, string? ApellidoMaterno, string? Tratamiento, string NombreCompleto,
    long InstitucionVersionId, string Institucion, string Cargo, DateOnly Inicio, DateOnly? Fin,
    bool Activo, bool Vigente, IReadOnlyList<FirmaDto> Firmas);
public sealed record FirmanteOpcionDto(long FirmanteId, long FirmaId, int FirmaVersion,
    string Nombre, string Cargo, string Institucion, long InstitucionVersionId);
public sealed record DocumentoFirmaDto(string Marcador, int Orden, string Nombre, string Cargo,
    string Institucion, int VersionPersona, int VersionFirma, DateTime AplicadoEn);
