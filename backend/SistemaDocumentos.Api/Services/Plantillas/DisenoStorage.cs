using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SistemaDocumentos.Api.Operations;

namespace SistemaDocumentos.Api.Services.Plantillas;

public sealed record DisenoGuardado(string NombreOriginal, string Uri, long Bytes, string Sha256);

public sealed class DisenoStorage
{
    private readonly string rootPath;
    private readonly ResourceStorage storage;
    private readonly PlantillasOptions options;

    public DisenoStorage(ResourceStorage storage, IOptions<PlantillasOptions> optionsAccessor)
    {
        options = optionsAccessor.Value;
        this.storage = storage;
        rootPath = storage.RootPath;
        Directory.CreateDirectory(rootPath);
    }

    public async Task<DisenoGuardado> SaveAsync(long plantillaId, int numero, JsonElement design, CancellationToken cancellationToken)
    {
        Validate(design);
        ValidateImageSources(design);
        var json = JsonSerializer.Serialize(design, new JsonSerializerOptions { WriteIndented = false });
        var bytes = Encoding.UTF8.GetBytes(json);

        if (bytes.Length > options.MaxDesignBytes)
        {
            throw PlantillasApiException.BadRequest($"El diseño supera el límite de {options.MaxDesignBytes / 1024 / 1024} MB.");
        }

        var storedName = $"{Guid.NewGuid():N}.json";
        var uri = $"plantillas/{storedName}";
        var path = Resolve(uri);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, bytes, cancellationToken);
        return new DisenoGuardado($"plantilla-{plantillaId}-v{numero}.json", uri, bytes.LongLength, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
    }

    public async Task<JsonDocument> ReadAsync(string uri, CancellationToken cancellationToken)
    {
        var path = Resolve(uri);
        if (!File.Exists(path))
        {
            throw PlantillasApiException.NotFound("El archivo JSON del diseño no está disponible.");
        }

        await using var stream = File.OpenRead(path);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    }

    public Task DeleteIfExistsAsync(string uri)
    {
        var path = Resolve(uri);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    public static void Validate(JsonElement design)
    {
        if (design.ValueKind != JsonValueKind.Object ||
            !design.TryGetProperty("canvas", out var canvas) || canvas.ValueKind != JsonValueKind.Object ||
            !canvas.TryGetProperty("objects", out var objects) || objects.ValueKind != JsonValueKind.Array)
        {
            throw PlantillasApiException.BadRequest("El JSON no corresponde a una instantánea completa del editor.");
        }

        if (!design.TryGetProperty("pageWidth", out var width) || width.ValueKind != JsonValueKind.Number || !width.TryGetDecimal(out var widthValue) || widthValue <= 0 ||
            !design.TryGetProperty("pageHeight", out var height) || height.ValueKind != JsonValueKind.Number || !height.TryGetDecimal(out var heightValue) || heightValue <= 0)
        {
            throw PlantillasApiException.BadRequest("El diseño debe incluir dimensiones de hoja válidas.");
        }
        EditorLayoutValidation.Validate(design);
        OficioDesignValidation.Validate(design);
    }

    private string Resolve(string uri) => storage.Resolve(uri);

    private static void ValidateImageSources(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Array) { foreach (var item in node.EnumerateArray()) ValidateImageSources(item); return; }
        if (node.ValueKind != JsonValueKind.Object) return;
        foreach (var property in node.EnumerateObject())
        {
            if (property.Name == "src" && property.Value.ValueKind == JsonValueKind.String)
            {
                var src = property.Value.GetString() ?? "";
                var comma = src.IndexOf(',');
                var limit = SistemaDocumentos.Hosting.UploadOptions.EditorImageBytes;
                if (comma < 0 || comma > 30 || src.Length > 4 * ((limit + 2) / 3) + 32)
                    throw PlantillasApiException.BadRequest("Las imágenes del diseño deben estar incrustadas (máximo 5 MB por imagen), no en URLs externas.");
                byte[] bytes;
                try { bytes = Convert.FromBase64String(src[(comma + 1)..]); }
                catch (FormatException) { throw PlantillasApiException.BadRequest("Imagen Base64 no válida."); }
                var valid = src[..comma].ToLowerInvariant() switch
                {
                    "data:image/png;base64" => bytes.Length >= 24 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137,80,78,71,13,10,26,10 }),
                    "data:image/jpeg;base64" => bytes.Length >= 4 && bytes[0] == 255 && bytes[1] == 216 && bytes[^2] == 255 && bytes[^1] == 217,
                    "data:image/webp;base64" => bytes.Length >= 12 && bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8),
                    "data:image/gif;base64" => bytes.Length >= 10 && (bytes.AsSpan(0, 6).SequenceEqual("GIF87a"u8) || bytes.AsSpan(0, 6).SequenceEqual("GIF89a"u8)),
                    _ => false
                };
                if (!valid || bytes.Length > limit) throw PlantillasApiException.BadRequest("Formato o tamaño de imagen no permitido.");
            }
            else ValidateImageSources(property.Value);
        }
    }
}
