using System.Text.Json;
using System.Text.RegularExpressions;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Documentos;

// Reads the complete snapshot, including textLayout.sourceText and nested Fabric groups.
// It never registers variables, changes a published design or supplies sample values.
public static partial class DocumentDesignVariables
{
    public static IReadOnlyList<string> RequiredKeys(JsonElement design)
    {
        var keys = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        void Read(JsonElement node)
        {
            if (node.ValueKind == JsonValueKind.Object)
                foreach (var property in node.EnumerateObject()) Read(property.Value);
            else if (node.ValueKind == JsonValueKind.Array)
                foreach (var child in node.EnumerateArray()) Read(child);
            else if (node.ValueKind == JsonValueKind.String)
                foreach (Match match in PlaceholderRegex().Matches(node.GetString()!))
                    keys.Add(match.Groups[1].Value.ToUpperInvariant());
        }
        Read(design);
        return keys.ToArray();
    }

    public static void RequireAssociated(JsonElement design, IEnumerable<string> associatedKeys,
        IEnumerable<string> automaticKeys)
    {
        var available = associatedKeys.Concat(automaticKeys).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = RequiredKeys(design).Where(key => !available.Contains(key)).ToArray();
        if (missing.Length == 0) return;

        throw PlantillasApiException.BadRequest(
            $"La plantilla contiene variables sin asociar: {string.Join(", ", missing)}. " +
            "Crea una nueva versión, asocia estas variables en Variables y publica la versión corregida. " +
            "Agregar columnas al Excel no sustituye la asociación en la plantilla.");
    }

    [GeneratedRegex(@"\{\{\s*([A-Za-z0-9_]+)\s*\}\}", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderRegex();
}
