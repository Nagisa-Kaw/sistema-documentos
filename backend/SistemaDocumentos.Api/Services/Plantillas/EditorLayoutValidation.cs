using System.Text.Json;

namespace SistemaDocumentos.Api.Services.Plantillas;

// Validación de configuración opt-in: no transforma ni migra JSON histórico.
public static class EditorLayoutValidation
{
    public static void Validate(JsonElement design)
    {
        Range(design, "pageWidth", 72, 2000, true);
        Range(design, "pageHeight", 72, 2000, true);
        Range(design, "gridSize", 5, 100);
        var count = 0;
        void Walk(JsonElement element, int depth)
        {
            if (++count > 50000 || depth > 48) throw Invalid();
            if (element.ValueKind == JsonValueKind.Array) { foreach (var child in element.EnumerateArray()) Walk(child, depth + 1); return; }
            if (element.ValueKind != JsonValueKind.Object) return;
            if (element.TryGetProperty("textLayout", out var p))
            {
                if (p.ValueKind != JsonValueKind.Object) throw Invalid();
                Range(p, "baseFontSize", 1, 160, true);
                Range(p, "minFontSize", 1, p.GetProperty("baseFontSize").GetDouble(), true);
                Range(p, "boxWidth", 1, 2000, true); Range(p, "boxHeight", 1, 2000, true);
                if (!p.TryGetProperty("sourceText", out var source) || source.ValueKind != JsonValueKind.String || source.GetString()!.Length > 20000) throw Invalid();
                if (!p.TryGetProperty("textTransform", out var mode) || mode.ValueKind != JsonValueKind.String || mode.GetString() is not ("normal" or "uppercase" or "lowercase")) throw Invalid();
                if (!p.TryGetProperty("fontFamily", out var font) || font.ValueKind != JsonValueKind.String || !SistemaDocumentos.Api.Services.Rendering.FontCatalog.IsAllowed(font.GetString())) throw Invalid();
                if (!p.TryGetProperty("textAlign", out var align) || align.ValueKind != JsonValueKind.String || align.GetString() is not ("left" or "center" or "right" or "justify")) throw Invalid();
                foreach (var name in new[] { "autoFit", "autoCenter" })
                    if (!p.TryGetProperty(name, out var flag) || flag.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) throw Invalid();
            }
            // Fabric conserva estos campos en objetos antiguos; límites amplios compatibles.
            Range(element, "fontSize", 1, 400); Range(element, "lineHeight", .5, 3);
            Range(element, "charSpacing", -100, 1000);
            Range(element, "opacity", 0, 1);
            foreach (var child in element.EnumerateObject()) Walk(child.Value, depth + 1);
        }
        Walk(design.GetProperty("canvas"), 0);
    }

    private static void Range(JsonElement node, string key, double min, double max, bool required = false)
    {
        if (!node.TryGetProperty(key, out var value)) { if (required) throw Invalid(); return; }
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var number) || !double.IsFinite(number) || number < min || number > max) throw Invalid();
    }
    private static PlantillasApiException Invalid() => PlantillasApiException.BadRequest("El diseño contiene dimensiones o propiedades tipográficas inválidas. Revisa página, interlineado y tamaño mínimo.");
}
