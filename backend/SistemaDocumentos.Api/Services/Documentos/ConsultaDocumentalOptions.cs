using System.ComponentModel.DataAnnotations;
using System.Text;

namespace SistemaDocumentos.Api.Services.Documentos;

// Semántica configurable sin limitar la creación libre de variables ni duplicar DocumentoDato.
public sealed class ConsultaDocumentalOptions
{
    [MinLength(1), MaxLength(30)] public string[] Nombre { get; set; } = ["NOMBRE", "NOMBRE_COMPLETO", "BENEFICIARIO", "NOMBRE_BENEFICIARIO", "NOMBRE_PARTICIPANTE", "ALUMNO"];
    [MinLength(1), MaxLength(30)] public string[] Curso { get; set; } = ["CURSO", "NOMBRE_CURSO"];
    [MinLength(1), MaxLength(30)] public string[] Evento { get; set; } = ["EVENTO", "NOMBRE_EVENTO"];
    [MaxLength(50)] public string[] TiposConstancia { get; set; } = ["CONSTANCIA"];
    internal static List<string> Keys(string[] aliases) => aliases.Select(x =>
        string.Concat(x.Normalize(NormalizationForm.FormD).Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark))
            .Replace("_", "").Replace("-", "").Replace(" ", "").ToUpperInvariant()).Distinct().ToList();
}
