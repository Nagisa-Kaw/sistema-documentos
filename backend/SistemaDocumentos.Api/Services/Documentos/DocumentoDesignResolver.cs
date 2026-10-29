using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Documentos;

public sealed partial class DocumentoDesignResolver
{
    public JsonElement Resolve(JsonElement source, IReadOnlyDictionary<string, string> values, string validationUrl, bool preview = false)
    {
        var root = JsonNode.Parse(source.GetRawText())
            ?? throw PlantillasApiException.BadRequest("El JSON de la plantilla está vacío.");
        ReplaceRecursive(root, values, validationUrl, preview);

        var result = root.ToJsonString();
        var unresolved = PlaceholderRegex().Match(result);
        if (unresolved.Success)
        {
            throw PlantillasApiException.BadRequest($"La plantilla contiene la variable sin valor {unresolved.Value}.");
        }

        using var document = JsonDocument.Parse(result);
        return document.RootElement.Clone();
    }

    private static void ReplaceRecursive(JsonNode? node, IReadOnlyDictionary<string, string> values, string validationUrl, bool preview)
    {
        if (node is JsonObject obj)
        {
            foreach (var property in obj.ToList()) ReplaceRecursive(property.Value, values, validationUrl, preview);

            // Compatibilidad acotada con el rótulo QR del diseño TEC: solo cambia el snapshot
            // resuelto de emisión. El recurso/versionado y las vistas previas conservan su texto.
            if (!preview && obj["data"] is JsonObject labelData &&
                (labelData["name"]?.ToString() == "Advertencia QR" || labelData["kind"]?.ToString() == "qr-status") &&
                obj["text"] is JsonValue label && label.TryGetValue<string>(out var labelText) &&
                PreviewQrLabelRegex().IsMatch(labelText))
            {
                obj["text"] = "QR DE VALIDACIÓN";
                if (labelData["textLayout"] is JsonObject layout) layout["sourceText"] = "QR DE VALIDACIÓN";
            }

            if (obj["data"] is JsonObject data &&
                string.Equals(data["kind"]?.GetValue<string>(), "qr", StringComparison.OrdinalIgnoreCase))
            {
                data["qrContent"] = validationUrl;
                // El diseño publicado conserva {{QR}}; el JSON resuelto ya no debe tener marcadores pendientes.
                data["variable"] = "QR";
            }
            return;
        }

        if (node is JsonArray array)
        {
            for (var index = 0; index < array.Count; index++) ReplaceRecursive(array[index], values, validationUrl, preview);
            return;
        }

        if (node is JsonValue value && value.TryGetValue<string>(out var text))
        {
            var replaced = PlaceholderRegex().Replace(text, match =>
            {
                var key = match.Groups[1].Value.Trim();
                return values.TryGetValue(key, out var replacement) ? replacement : match.Value;
            });
            value.ReplaceWith(replaced);
        }
    }

    [GeneratedRegex(@"\{\{\s*([A-Za-z0-9_]+)\s*\}\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderRegex();

    [GeneratedRegex(@"\AQR\s+DE\s+VISTA\s+PREVIA\s+NO\s+EMITIDO\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PreviewQrLabelRegex();
}
