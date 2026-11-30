using System.Globalization;
using System.Text.RegularExpressions;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Documentos;

public static class FolioFormato
{
    public const string Default = "{PREFIJO}-{AAAA}-{CONSECUTIVO:6}";
    public static int Validate(string prefijo, string formato)
    {
        if (!Regex.IsMatch(prefijo ?? "", @"\A[A-Z][A-Z0-9]{0,39}\z"))
            throw PlantillasApiException.BadRequest("El prefijo debe iniciar con letra mayúscula y contener solo A-Z y 0-9 (máximo 40).");
        var match = Regex.Match(formato ?? "", @"\A\{PREFIJO\}-\{AAAA\}-\{CONSECUTIVO:(?<n>[1-9]|1[0-2])\}\z");
        if (!match.Success) throw PlantillasApiException.BadRequest("Usa {PREFIJO}-{AAAA}-{CONSECUTIVO:N}, con N entre 1 y 12.");
        return int.Parse(match.Groups["n"].Value, CultureInfo.InvariantCulture);
    }
    public static string Render(string prefix, string format, int year, long number) =>
        $"{prefix}-{year:0000}-{number.ToString("D" + Validate(prefix, format), CultureInfo.InvariantCulture)}";
}
