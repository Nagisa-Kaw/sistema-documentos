using System.Collections.Concurrent;

namespace SistemaDocumentos.Api.Services.Rendering;

// Debe coincidir con fontCatalog de wwwroot/js/documento-layout.js. Las fuentes incluidas se compilan
// como recursos (wwwroot/fonts, licencia OFL) y el renderer las inyecta como data: URLs, sin red.
public static class FontCatalog
{
    // Fuentes de Word/Windows: se usa la instalada; las que tienen sustituto libre con las mismas medidas
    // lo traen incluido para Mac/Linux (local() primero, luego el archivo).
    public static readonly string[] SystemFonts = ["Arial", "Arial Black", "Book Antiqua", "Bookman Old Style", "Calibri", "Calibri Light",
        "Cambria", "Candara", "Century Gothic", "Comic Sans MS", "Consolas", "Constantia", "Corbel", "Courier New", "Franklin Gothic Medium",
        "Garamond", "Georgia", "Gill Sans MT", "Impact", "Lucida Sans Unicode", "Palatino Linotype", "Segoe UI", "Tahoma", "Times New Roman",
        "Trebuchet MS", "Verdana"];
    public static readonly string[] BundledFonts = ["Montserrat", "Open Sans", "Lato", "Roboto", "Merriweather", "Playfair Display",
        "EB Garamond", "Cinzel", "Great Vibes", "Dancing Script"];
    public static readonly string[] Names = [.. SystemFonts, .. BundledFonts];

    // Familia → prefijo de sus archivos woff2 en wwwroot/fonts.
    private static readonly Dictionary<string, string> Files = new(StringComparer.Ordinal)
    {
        ["Arial"] = "Arimo", ["Times New Roman"] = "Tinos", ["Courier New"] = "Cousine", ["Calibri"] = "Carlito", ["Cambria"] = "Caladea",
        ["Georgia"] = "Gelasio", ["Montserrat"] = "Montserrat", ["Open Sans"] = "OpenSans", ["Lato"] = "Lato", ["Roboto"] = "Roboto",
        ["Merriweather"] = "Merriweather", ["Playfair Display"] = "PlayfairDisplay", ["EB Garamond"] = "EBGaramond", ["Cinzel"] = "Cinzel",
        ["Great Vibes"] = "GreatVibes", ["Dancing Script"] = "DancingScript"
    };

    public static bool IsAllowed(string? font) => font is not null && Names.Contains(font, StringComparer.Ordinal);

    private const string Prefix = "Rendering.fonts.";
    private static readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> cache = new(StringComparer.Ordinal);

    // Archivo woff2 → data: URL de cada estilo de las familias incluidas pedidas.
    public static IReadOnlyDictionary<string, string> DataUrls(IEnumerable<string> fonts)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var font in fonts.Distinct(StringComparer.Ordinal).Where(Files.ContainsKey))
            foreach (var (file, url) in cache.GetOrAdd(font, Load)) result[file] = url;
        return result;
    }

    private static IReadOnlyDictionary<string, string> Load(string font)
    {
        var assembly = typeof(FontCatalog).Assembly;
        var slug = Prefix + Files[font] + "-";
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(slug, StringComparison.Ordinal) && n.EndsWith(".woff2", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var buffer = new MemoryStream(); stream.CopyTo(buffer);
            files[name[Prefix.Length..]] = "data:font/woff2;base64," + Convert.ToBase64String(buffer.ToArray());
        }
        if (files.Count == 0) throw new InvalidOperationException("Falta un archivo de fuente compilado del renderer.");
        return files;
    }
}
