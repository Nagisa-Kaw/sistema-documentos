using System.Text.Json;
using System.Text.RegularExpressions;

namespace SistemaDocumentos.Api.Services.Plantillas;

// Canonical Delta, never HTML. Unknown attributes/embeds are rejected on the server.
public static partial class OficioDesignValidation
{
    public const int MaxPages = 60;
    public static bool IsOficio(JsonElement design) => design.TryGetProperty("editorMode", out var mode) && mode.ValueKind == JsonValueKind.String && mode.GetString() == "oficio-v1";
    private static readonly string[] Fields = ["membrete", "numero", "lugarFecha", "destinatario", "cargoDestinatario", "institucionDestinatario", "asunto", "cierre", "pie"];
    public static void Validate(JsonElement design)
    {
        if (design.TryGetProperty("editorMode", out var mode) && (mode.ValueKind != JsonValueKind.String || mode.GetString() is not ("oficio-v1" or "visual"))) throw Invalid();
        if (!IsOficio(design)) return;
        foreach (var element in design.GetProperty("canvas").GetProperty("objects").EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object ||
                !data.TryGetProperty("kind", out var kind) || kind.ValueKind != JsonValueKind.String || !element.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String ||
                !(kind.GetString() == "firmante" && string.Equals(type.GetString(), "Group", StringComparison.OrdinalIgnoreCase) ||
                  kind.GetString() == "institutionLogo" && string.Equals(type.GetString(), "Image", StringComparison.OrdinalIgnoreCase)))
                throw PlantillasApiException.BadRequest("En Oficios el canvas solo contiene referencias institucionales. Utiliza el editor visual para imágenes o figuras libres.");
        }
        if (!design.TryGetProperty("oficio", out var o) || o.ValueKind != JsonValueKind.Object) throw Invalid();
        Only(o, ["fields", "body", "margins", "fontFamily", "fontSize", "lineHeight", "headerMode", "footerMode", "showLogo", "showQr"]);
        if (!o.TryGetProperty("fields", out var fields) || fields.ValueKind != JsonValueKind.Object) throw Invalid();
        Only(fields, Fields);
        foreach (var p in fields.EnumerateObject()) if (p.Value.ValueKind != JsonValueKind.String || p.Value.GetString()!.Length > 2000) throw Invalid();
        StringChoice(o, "fontFamily", SistemaDocumentos.Api.Services.Rendering.FontCatalog.Names); Range(o, "fontSize", 8, 24); Range(o, "lineHeight", 1, 2);
        StringChoice(o, "headerMode", ["first", "all"]); StringChoice(o, "footerMode", ["first", "last", "all"]);
        foreach (var key in new[] { "showLogo", "showQr" }) if (!o.TryGetProperty(key, out var b) || b.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) throw Invalid();
        if (!o.TryGetProperty("margins", out var margins) || margins.ValueKind != JsonValueKind.Object) throw Invalid();
        Only(margins, ["top", "bottom", "left", "right"]);
        foreach (var key in new[] { "top", "bottom", "left", "right" }) Range(margins, key, 18, 144);
        if (design.GetProperty("pageWidth").GetDouble() - margins.GetProperty("left").GetDouble() - margins.GetProperty("right").GetDouble() < 120 ||
            design.GetProperty("pageHeight").GetDouble() - margins.GetProperty("top").GetDouble() - margins.GetProperty("bottom").GetDouble() < 180) throw Invalid();
        if (!o.TryGetProperty("body", out var body) || body.ValueKind != JsonValueKind.Object) throw Invalid();
        Only(body, ["ops"]);
        if (!body.TryGetProperty("ops", out var ops) || ops.ValueKind != JsonValueKind.Array || ops.GetArrayLength() is < 1 or > 4000) throw Invalid();
        var length = 0; var links = 0; var paragraphs = 0; var fullText = new System.Text.StringBuilder(); var intactVariables = new List<string>();
        foreach (var op in ops.EnumerateArray())
        {
            if (op.ValueKind != JsonValueKind.Object) throw Invalid(); Only(op, ["insert", "attributes"]);
            if (!op.TryGetProperty("insert", out var insert)) throw Invalid();
            if (insert.ValueKind == JsonValueKind.String)
            {
                var text = insert.GetString()!; length += text.Length; paragraphs += text.Count(c => c == '\n'); fullText.Append(text);
                intactVariables.AddRange(VariableRegex().Matches(text).Select(m => m.Value));
            }
            else if (insert.ValueKind == JsonValueKind.Object) { Only(insert, ["pageBreak"]); if (!insert.TryGetProperty("pageBreak", out var b) || b.ValueKind != JsonValueKind.True) throw Invalid(); paragraphs++; }
            else throw Invalid();
            if (!op.TryGetProperty("attributes", out var a)) continue;
            if (a.ValueKind != JsonValueKind.Object) throw Invalid(); Only(a, ["bold", "italic", "underline", "align", "list", "link", "lineHeight", "spaceBefore", "spaceAfter"]);
            foreach (var p in a.EnumerateObject()) switch (p.Name)
            {
                case "bold": case "italic": case "underline": if (p.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) throw Invalid(); break;
                case "align": StringChoice(a, p.Name, ["left", "center", "right", "justify"]); break;
                case "list": StringChoice(a, p.Name, ["bullet", "ordered"]); break;
                case "lineHeight": Range(a, p.Name, 1, 2); break;
                case "spaceBefore": case "spaceAfter": Range(a, p.Name, 0, 36); break;
                case "link":
                    if (++links > 200 || p.Value.ValueKind != JsonValueKind.String || p.Value.GetString()!.Length > 2000 ||
                        !Uri.TryCreate(p.Value.GetString(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo) ||
                        p.Value.GetString()!.Any(char.IsControl)) throw Invalid(); break;
            }
        }
        if (length is < 1 or > 100000 || paragraphs > 2000 || !fullText.ToString().EndsWith('\n')) throw Invalid();
        // A placeholder is one styled text run; reject splitting its delimiters across runs.
        if (!VariableRegex().Matches(fullText.ToString()).Select(m => m.Value).SequenceEqual(intactVariables))
            throw PlantillasApiException.BadRequest("Aplica formato a la variable completa, no a una parte de sus llaves o nombre.");
    }
    public static string[] VariableKeys(JsonElement design) => !IsOficio(design) ? [] : VariableRegex().Matches(design.GetProperty("oficio").GetRawText()).Select(m => m.Groups[1].Value.ToUpperInvariant()).Distinct().ToArray();
    private static void Only(JsonElement node, string[] allowed) { foreach (var p in node.EnumerateObject()) if (!allowed.Contains(p.Name, StringComparer.Ordinal)) throw Invalid(); }
    private static void StringChoice(JsonElement node, string key, string[] allowed) { if (!node.TryGetProperty(key, out var v) || v.ValueKind != JsonValueKind.String || !allowed.Contains(v.GetString(), StringComparer.Ordinal)) throw Invalid(); }
    private static void Range(JsonElement node, string key, double min, double max) { if (!node.TryGetProperty(key, out var v) || v.ValueKind != JsonValueKind.Number || !v.TryGetDouble(out var d) || !double.IsFinite(d) || d < min || d > max) throw Invalid(); }
    private static PlantillasApiException Invalid() => PlantillasApiException.BadRequest("El oficio contiene estructura, formato, enlaces o límites no admitidos. No se acepta HTML ni contenido activo.");
    [GeneratedRegex(@"\{\{\s*([A-Za-z0-9_]{1,80})\s*\}\}", RegexOptions.CultureInvariant)]
    private static partial Regex VariableRegex();
}
