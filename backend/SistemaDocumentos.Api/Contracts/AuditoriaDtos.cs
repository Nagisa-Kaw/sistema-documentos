namespace SistemaDocumentos.Api.Contracts;

public sealed class AuditoriaFiltro
{
    public DateTime? Desde { get; set; }
    public DateTime? Hasta { get; set; }
    public DateTime? Corte { get; set; }
    public string? Usuario { get; set; }
    public string? Accion { get; set; }
    public string? Entidad { get; set; }
    public string? Resultado { get; set; }
    public string? Buscar { get; set; }
    public int Pagina { get; set; } = 1;
    public int Tamano { get; set; } = 25;
}
public sealed class AuditoriaEventoDto
{
    public string Fuente { get; set; } = "";
    public long Id { get; set; }
    public DateTime FechaUtc { get; set; }
    public string? UsuarioId { get; set; }
    public string Usuario { get; set; } = "";
    public string Accion { get; set; } = "";
    public string Entidad { get; set; } = "";
    public string Referencia { get; set; } = "";
    public string Resultado { get; set; } = "";
}
public sealed record AuditoriaPaginaDto(IReadOnlyList<AuditoriaEventoDto> Items, int Total, int Pagina, int Tamano, DateTime Corte);
public sealed record AuditoriaDetalleDto(AuditoriaEventoDto Evento, IReadOnlyDictionary<string, string> Datos);
