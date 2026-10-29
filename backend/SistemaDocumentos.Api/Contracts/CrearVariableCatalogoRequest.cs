using System.ComponentModel.DataAnnotations;

namespace SistemaDocumentos.Api.Contracts;

// Solo variables de captura: recursos, firmas y valores automáticos tienen sus propios contratos.
public sealed class CrearVariableCatalogoRequest
{
    [Required, StringLength(80), RegularExpression("^[A-Z][A-Z0-9_]{0,79}$")]
    public string Clave { get; init; } = "";
    [Required, RegularExpression("^(TEXTO|NUMERO|FECHA|BOOLEANO)$")]
    public string Tipo { get; init; } = "";
    [StringLength(500)]
    public string? Descripcion { get; init; }
}
