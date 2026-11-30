using System.Text.Json;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Rendering;

public static class RenderDesignGuard
{
    private static readonly HashSet<string> Types = new(StringComparer.OrdinalIgnoreCase)
        { "Text", "FabricText", "IText", "Textbox", "Group", "Image", "FabricImage", "Rect", "Circle", "Ellipse", "Triangle", "Line", "Polygon", "Polyline", "Path" };

    public static void Validate(DocumentRenderInput input, RenderingOptions options)
    {
        if (input.Width is < 72 or > 2000 || input.Height is < 72 or > 2000) throw Invalid();
        DisenoStorage.Validate(input.Design);
        // La metadata existente es decimal(10,2); JSON canónico admite conversión física a 4 decimales.
        // Solo se tolera su redondeo, no otra página ni dimensiones aportadas por cliente.
        if (Math.Abs(input.Design.GetProperty("pageWidth").GetDecimal() - input.Width) > .01m ||
            Math.Abs(input.Design.GetProperty("pageHeight").GetDecimal() - input.Height) > .01m) throw Invalid();
        var count = 0;
        void Walk(JsonElement node, int depth)
        {
            if (depth > 48 || ++count > 50000) throw Invalid();
            if (node.ValueKind == JsonValueKind.Array) { foreach (var child in node.EnumerateArray()) Walk(child, depth + 1); return; }
            if (node.ValueKind != JsonValueKind.Object) return;
            foreach (var property in node.EnumerateObject())
            {
                if (property.Name is "__proto__" or "constructor" or "prototype") throw Invalid();
                if (property.Name is "src" or "source" && property.Value.ValueKind == JsonValueKind.String)
                {
                    var value = property.Value.GetString() ?? "";
                    if (!(value.StartsWith("data:image/png;base64,", StringComparison.Ordinal) || value.StartsWith("data:image/jpeg;base64,", StringComparison.Ordinal) ||
                          value.StartsWith("data:image/gif;base64,", StringComparison.Ordinal) || value.StartsWith("data:image/webp;base64,", StringComparison.Ordinal))) throw Invalid();
                }
                if (property.Name == "fontFamily" && (property.Value.ValueKind != JsonValueKind.String || !options.AllowedFonts.Contains(property.Value.GetString(), StringComparer.Ordinal)))
                    throw PlantillasApiException.BadRequest("La plantilla utiliza una fuente no admitida por el renderer. Revisa la configuración de fuentes del servidor.");
                Walk(property.Value, depth + 1);
            }
        }
        Walk(input.Design, 0);
        var objects = 0;
        void Elements(JsonElement node)
        {
            if (++objects > 1000 || node.ValueKind != JsonValueKind.Object || !node.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String || !Types.Contains(type.GetString() ?? "")) throw Invalid();
            if (node.TryGetProperty("objects", out var children)) { if (children.ValueKind != JsonValueKind.Array) throw Invalid(); foreach (var child in children.EnumerateArray()) Elements(child); }
            if (node.TryGetProperty("clipPath", out var clip) && clip.ValueKind == JsonValueKind.Object) Elements(clip);
        }
        var canvas = input.Design.GetProperty("canvas");
        foreach (var element in canvas.GetProperty("objects").EnumerateArray()) Elements(element);
        foreach (var name in new[] { "backgroundImage", "overlayImage", "clipPath" })
            if (canvas.TryGetProperty(name, out var element) && element.ValueKind == JsonValueKind.Object) Elements(element);
    }
    private static PlantillasApiException Invalid() => PlantillasApiException.BadRequest("La plantilla contiene dimensiones, elementos o recursos no admitidos para render oficial.");
}
