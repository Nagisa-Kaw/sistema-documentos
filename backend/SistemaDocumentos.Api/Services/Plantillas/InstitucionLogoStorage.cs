using System.Security.Cryptography;
using SistemaDocumentos.Api.Models.Plantillas;
using SistemaDocumentos.Api.Services.Firmantes;

namespace SistemaDocumentos.Api.Services.Plantillas;

public sealed class InstitucionLogoStorage(IHostEnvironment environment)
{
    private readonly string root = Path.Combine(environment.ContentRootPath, "App_Data", "recursos", "instituciones");
    public async Task<Recurso> SaveAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length > FirmaStorage.MaxBytes) throw PlantillasApiException.BadRequest("El logo supera 2 MB.");
        if (file.ContentType != "image/png" || !Path.GetExtension(file.FileName).Equals(".png", StringComparison.OrdinalIgnoreCase))
            throw PlantillasApiException.BadRequest("El logo institucional admite PNG, máximo 2 MB.");
        using var stream = new MemoryStream(); await file.CopyToAsync(stream, ct); var bytes = stream.ToArray();
        FirmaStorage.Validate(bytes, "image/png", ".png");
        Directory.CreateDirectory(root); var name = Guid.NewGuid().ToString("N") + ".png";
        await File.WriteAllBytesAsync(Path.Combine(root, name), bytes, ct);
        return new Recurso { NombreOriginal = "logo-institucional.png", Uri = "instituciones/" + name, Mime = "image/png",
            Bytes = bytes.Length, Sha256 = Convert.ToHexString(SHA256.HashData(bytes)), CreadoEn = DateTime.UtcNow };
    }
    public async Task<byte[]> ReadAsync(Recurso resource, CancellationToken ct)
    {
        var path = Resolve(resource.Uri);
        if (!File.Exists(path) || new FileInfo(path).Length != resource.Bytes || resource.Bytes > FirmaStorage.MaxBytes)
            throw PlantillasApiException.Conflict("El logo institucional no está disponible o su integridad cambió.");
        var bytes = await File.ReadAllBytesAsync(path, ct);
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(resource.Sha256, StringComparison.OrdinalIgnoreCase))
            throw PlantillasApiException.Conflict("La integridad del logo institucional no es válida.");
        FirmaStorage.Validate(bytes, "image/png", ".png"); return bytes;
    }
    public void Cleanup(Recurso resource) { var path = Resolve(resource.Uri); if (File.Exists(path)) File.Delete(path); }
    private string Resolve(string uri)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(uri, @"^instituciones/[a-f0-9]{32}\.png$"))
            throw PlantillasApiException.BadRequest("Referencia de logo no permitida.");
        return Path.Combine(root, Path.GetFileName(uri));
    }
}
