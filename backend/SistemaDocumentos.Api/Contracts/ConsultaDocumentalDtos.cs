namespace SistemaDocumentos.Api.Contracts;

public sealed class DocumentoBusquedaFiltro
{
    public string? Nombre { get; set; }
    public string? Folio { get; set; }
    public bool FolioExacto { get; set; }
    public string? Curso { get; set; }
    public bool CursoExacto { get; set; }
    public string? Evento { get; set; }
    public bool EventoExacto { get; set; }
    public int? Anio { get; set; }
    public string? Firmante { get; set; }
    public long? FirmanteId { get; set; }
    public string? Tipo { get; set; }
    public long? TipoId { get; set; }
    public Guid? Lote { get; set; }
    public string? Institucion { get; set; }
    public long? InstitucionId { get; set; }
    public DateOnly? Fecha { get; set; }
    public DateOnly? Desde { get; set; }
    public DateOnly? Hasta { get; set; }
    public string? Estado { get; set; }
    public int Pagina { get; set; } = 1;
    public int Tamano { get; set; } = 25;
    public string Orden { get; set; } = "fecha";
    public bool Ascendente { get; set; }
}

public sealed record FirmanteBusquedaDto(long Id, string Nombre, string Cargo);
public sealed class DocumentoBusquedaDto
{
    public long Id { get; set; }
    public required string Folio { get; set; }
    public string? Nombre { get; set; }
    public required string Tipo { get; set; }
    public required string Institucion { get; set; }
    public DateTime FechaUtc { get; set; }
    public string Estado { get; set; } = "";
    public Guid? Lote { get; set; }
    public IReadOnlyList<FirmanteBusquedaDto> Firmantes { get; set; } = [];
    [System.Text.Json.Serialization.JsonIgnore]
    public Models.Documentos.EstadoDocumento EstadoGuardado { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public DateTime? VenceEl { get; set; }
}
public sealed record DocumentoBusquedaPaginaDto(IReadOnlyList<DocumentoBusquedaDto> Elementos, int Total, int Pagina, int Tamano);
public sealed class DashboardFiltro
{
    public int? Anio { get; set; }
    public DateOnly? Desde { get; set; }
    public DateOnly? Hasta { get; set; }
}
public sealed class EstadisticaGrupoDto
{
    public string? Clave { get; set; }
    public string Etiqueta { get; set; } = "";
    public int Total { get; set; }
}
public sealed record ActividadDashboardDto(DateTime FechaUtc, string Accion, string Modulo, string Resultado);
public sealed record DashboardDto(
    int Generados, int Constancias, int Vigentes, int Vencidos, int Cancelados, int Revocados,
    int DocumentosValidadosQr, int IntentosQr, int ValidacionesQrExitosas,
    IReadOnlyList<EstadisticaGrupoDto> PorTipo, IReadOnlyList<EstadisticaGrupoDto> PorCurso,
    IReadOnlyList<EstadisticaGrupoDto> PorEvento, IReadOnlyList<EstadisticaGrupoDto> PorAnio,
    IReadOnlyList<EstadisticaGrupoDto> PorFirmante, IReadOnlyList<ActividadDashboardDto> Actividad,
    IReadOnlyList<DocumentoBusquedaDto> UltimosDocumentos, DateTime CalculadoEnUtc);
