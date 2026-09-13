namespace SistemaDocumentos.Api.Models.Documentos;

public enum ResultadoValidacion
{
    Valido,
    Vencido,
    Cancelado,
    Revocado,
    NoEncontrado
}

// Auditoría de consultas públicas: nunca almacena el token ni el código en claro.
public sealed class Validacion
{
    public long Id { get; set; }
    public long? DocumentoId { get; set; }
    public DateTime ConsultadoEn { get; set; }
    public ResultadoValidacion Resultado { get; set; }
    public required string Metodo { get; set; }
    public required string IdentificadorHash { get; set; }
    public string? Ip { get; set; }
    public string? UserAgent { get; set; }

    public Documento? Documento { get; set; }
}
