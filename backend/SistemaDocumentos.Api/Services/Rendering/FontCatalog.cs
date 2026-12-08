using System.Collections.Concurrent;

namespace SistemaDocumentos.Api.Services.Rendering;

// Debe coincidir con fontCatalog de wwwroot/js/documento-layout.js. Las fuentes incluidas se compilan
// como recursos (wwwroot/fonts, licencia OFL) y el renderer las inyecta como data: URLs, sin red.
public static class FontCatalog
{
    public static readonly string[] SystemFonts = ["Arial", "Times New Roman"];
    public static readonly string[] BundledFonts = ["Montserrat", "Open Sans", "Lato", "Roboto", "Merriweather", "Playfair Display",
        "EB Garamond", "Cinzel", "Great Vibes", "Dancing Script"];
    public static readonly string[] Names = [.. SystemFonts, .. BundledFonts];

    public static bool IsAllowed(string? font) => font is not null && Names.Contains(font, StringComparer.Ordinal);

    private const string Prefix = "Rendering.fonts.";
    private static readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> cache = new(StringComparer.Ordinal);

    // Archivo woff2 → data: URL de cada estilo de las familias incluidas pedidas.
    public static IReadOnlyDictionary<string, string> DataUrls(IEnumerable<string> fonts)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var font in fonts.Distinct(StringComparer.Ordinal).Where(f => BundledFonts.Contains(f, StringComparer.Ordinal)))
            foreach (var (file, url) in cache.GetOrAdd(font, Load)) result[file] = url;
        return result;
    }

    private static IReadOnlyDictionary<string, string> Load(string font)
    {
        var assembly = typeof(FontCatalog).Assembly;
        var slug = Prefix + font.Replace(" ", "", StringComparison.Ordinal) + "-";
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
