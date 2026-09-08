using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace SistemaDocumentos.Api.Services.Plantillas;

public sealed record DisenoGuardado(string NombreOriginal, string Uri, long Bytes, string Sha256);

public sealed class DisenoStorage
{
    private readonly string rootPath;
    private readonly PlantillasOptions options;

    public DisenoStorage(IHostEnvironment environment, IOptions<PlantillasOptions> optionsAccessor)
    {
        options = optionsAccessor.Value;
        rootPath = Path.GetFullPath(Path.IsPathRooted(options.StoragePath)
            ? options.StoragePath
            : Path.Combine(environment.ContentRootPath, options.StoragePath));
        Directory.CreateDirectory(rootPath);
    }

    public async Task<DisenoGuardado> SaveAsync(long plantillaId, int numero, JsonElement design, CancellationToken cancellationToken)
    {
        Validate(design);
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

        if (!design.TryGetProperty("pageWidth", out var width) || !width.TryGetDecimal(out var widthValue) || widthValue <= 0 ||
            !design.TryGetProperty("pageHeight", out var height) || !height.TryGetDecimal(out var heightValue) || heightValue <= 0)
        {
            throw PlantillasApiException.BadRequest("El diseño debe incluir dimensiones de hoja válidas.");
        }
    }

    private string Resolve(string uri)
    {
        var normalized = uri.Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(rootPath, normalized));
        var allowedPrefix = rootPath.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(allowedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw PlantillasApiException.BadRequest("La URI del recurso no es válida.");
        }
        return fullPath;
    }
}
