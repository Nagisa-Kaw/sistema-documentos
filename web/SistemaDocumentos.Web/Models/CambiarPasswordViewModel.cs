using System.ComponentModel.DataAnnotations;

namespace SistemaDocumentos.Web.Models;

public sealed class CambiarPasswordViewModel
{
    [Required, DataType(DataType.Password)] public string Actual { get; set; } = "";
    [Required, StringLength(256, MinimumLength = 12), DataType(DataType.Password)] public string Nueva { get; set; } = "";
    [Required, Compare(nameof(Nueva)), DataType(DataType.Password)] public string Confirmacion { get; set; } = "";
}
