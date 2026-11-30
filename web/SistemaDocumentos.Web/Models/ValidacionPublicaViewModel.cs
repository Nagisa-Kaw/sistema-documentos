namespace SistemaDocumentos.Web.Models;

public sealed class ValidacionPublicaViewModel
{
    public string? CodigoIngresado { get; set; }
    public bool ConsultaRealizada { get; set; }
    public bool ErrorServicio { get; set; }
    public bool DesdeQr { get; set; }
    public ResultadoValidacionPublica? Resultado { get; set; }
}

public sealed class ResultadoValidacionPublica
{
    public bool EsValido { get; set; }
    public string Resultado { get; set; } = "NoEncontrado";
    public string? Folio { get; set; }
    public string? Estado { get; set; }
    public string? TipoDocumento { get; set; }
    public string? Institucion { get; set; }
    public DateTime? EmitidoEn { get; set; }
    public DateTime? VenceEl { get; set; }
    public DateTime? EstadoCambiadoEn { get; set; }
}
