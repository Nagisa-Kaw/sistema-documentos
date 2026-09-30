using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Documentos;

// Comprobación conservadora del sobre clásico emitido por jsPDF. NO es un parser de PDF,
// antivirus, verificación de firmas ni prueba de correspondencia visual con la plantilla.
public static class PdfEnvelopeValidator
{
    public static void Validate(byte[] bytes, decimal width, decimal height)
    {
        var text = Encoding.Latin1.GetString(bytes);
        Match Match(string pattern) => Regex.Match(text, pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        try
        {
            var end = Match(@"startxref\s+(\d+)\s+%%EOF\s*\z");
            if (bytes.Length < 100 || !text.StartsWith("%PDF-1.", StringComparison.Ordinal) || !end.Success ||
                !int.TryParse(end.Groups[1].Value, out var offset) || offset < 9 || offset >= bytes.Length - 4 ||
                !text.AsSpan(offset, 4).SequenceEqual("xref")) throw Invalid();
            if (!Match(@"/Type\s*/Catalog\b").Success || !Match(@"/Type\s*/Page\b").Success ||
                !Match(@"/Count\s+1\b").Success || !Match(@"/Root\s+\d+\s+0\s+R").Success) throw Invalid();
            var box = Match(@"/MediaBox\s*\[\s*0(?:\.0*)?\s+0(?:\.0*)?\s+([0-9.]+)\s+([0-9.]+)\s*\]");
            if (!box.Success || !decimal.TryParse(box.Groups[1].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var actualWidth) ||
                !decimal.TryParse(box.Groups[2].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var actualHeight) ||
                Math.Abs(actualWidth - width) > 1 || Math.Abs(actualHeight - height) > 1) throw Invalid();
            // Rechazo de marcadores explícitos, no pretende detectar nombres ofuscados ni contenido activo arbitrario.
            if (Match(@"/(?:JavaScript|JS|Launch|EmbeddedFile|Encrypt|AcroForm)\b").Success) throw Invalid();
        }
        catch (RegexMatchTimeoutException) { throw Invalid(); }
    }
    private static PlantillasApiException Invalid() => PlantillasApiException.BadRequest("El PDF no tiene la estructura o dimensiones esperadas para esta preparación.");
}
