using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Documentos;

// Sobre clásico de jsPDF y objetos leídos por PDFsharp. No es antivirus, verificación
// criptográfica de firmas ni prueba de correspondencia visual con la plantilla.
public static class PdfEnvelopeValidator
{
    public static void Validate(byte[] bytes, decimal width, decimal height, int maxPages = 1)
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
                !Match(@"/Root\s+\d+\s+0\s+R").Success) throw Invalid();
            var box = Match(@"/MediaBox\s*\[\s*0(?:\.0*)?\s+0(?:\.0*)?\s+([0-9.]+)\s+([0-9.]+)\s*\]");
            if (!box.Success || !decimal.TryParse(box.Groups[1].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var actualWidth) ||
                !decimal.TryParse(box.Groups[2].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var actualHeight) ||
                Math.Abs(actualWidth - width) > 1 || Math.Abs(actualHeight - height) > 1) throw Invalid();
            // Buscar nombres en objetos PDF, NUNCA en bytes comprimidos de imágenes.
            // Un PNG/QR puede contener por coincidencia "/JS" dentro de un stream Flate.
            using var stream = new MemoryStream(bytes, false);
            using var pdf = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
            if (maxPages is < 1 or > OficioDesignValidation.MaxPages || pdf.PageCount < 1 || pdf.PageCount > maxPages) throw Invalid();
            foreach (var page in pdf.Pages)
                if (Math.Abs(page.Width.Point - (double)width) > 1 || Math.Abs(page.Height.Point - (double)height) > 1) throw Invalid();
            var forbidden = new HashSet<string>(StringComparer.Ordinal) { "/JavaScript", "/JS", "/Launch", "/EmbeddedFile", "/Encrypt", "/AcroForm" };
            var visited = new HashSet<PdfItem>(ReferenceEqualityComparer.Instance);
            var count = 0;
            void Inspect(PdfItem? item, int depth)
            {
                if (item is null) return;
                if (!visited.Add(item)) return;
                if (++count > 20000 || depth > 64) throw Invalid();
                if (item is PdfName name && forbidden.Contains(name.Value)) throw Invalid();
                if (item is PdfReference reference) { Inspect(reference.Value, depth + 1); return; }
                if (item is PdfDictionary dictionary)
                    foreach (var key in dictionary.Elements.Keys) { if (forbidden.Contains(key)) throw Invalid(); Inspect(dictionary.Elements[key], depth + 1); }
                else if (item is PdfArray array)
                    foreach (var value in array.Elements) Inspect(value, depth + 1);
            }
            foreach (var item in pdf.Internals.GetAllObjects()) Inspect(item, 0);
        }
        catch (RegexMatchTimeoutException) { throw Invalid(); }
        catch (PdfReaderException) { throw Invalid(); }
    }
    private static PlantillasApiException Invalid() => PlantillasApiException.BadRequest("El PDF no tiene la estructura o dimensiones esperadas para esta preparación.");
}
