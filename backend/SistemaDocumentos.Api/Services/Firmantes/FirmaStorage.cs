using System.Buffers.Binary;
using System.Security.Cryptography;
using SistemaDocumentos.Api.Operations;
using SistemaDocumentos.Api.Models.Plantillas;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Firmantes;

public sealed record FirmaImagen(byte[] Bytes, string Mime, int Width, int Height)
{
    public string DataUrl => $"data:{Mime};base64,{Convert.ToBase64String(Bytes)}";
}

public sealed class FirmaStorage(ResourceStorage storage)
{
    public const int MaxBytes = SistemaDocumentos.Hosting.UploadOptions.ImageBytes;
    private readonly string root = storage.Resolve("firmas");

    public static (int Width, int Height) Validate(byte[] bytes, string mime, string extension)
    {
        if (bytes.Length == 0 || bytes.Length > MaxBytes) throw PlantillasApiException.BadRequest("La imagen debe pesar entre 1 byte y 2 MB.");
        int width = 0, height = 0;
        if (mime == "image/png" && extension == ".png")
        {
            if (bytes.Length < 57 || !bytes.AsSpan(0, 8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}) ||
                !bytes.AsSpan(12, 4).SequenceEqual("IHDR"u8)) throw Invalid();
            var offset = 8; var data = false; var ended = false;
            while (offset + 12 <= bytes.Length)
            {
                var length = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset, 4));
                if (length > MaxBytes || offset + 12L + length > bytes.Length) throw Invalid();
                var size = (int)length;
                var chunk = bytes.AsSpan(offset + 4, size + 4);
                uint crc = 0xffffffff;
                foreach (var value in chunk) { crc ^= value; for (var i = 0; i < 8; i++) crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0u : 0xedb88320u); }
                if (~crc != BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset + 8 + size, 4))) throw Invalid();
                if (chunk[..4].SequenceEqual("IHDR"u8))
                {
                    if (offset != 8 || size != 13) throw Invalid();
                    width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(offset + 8, 4));
                    height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(offset + 12, 4));
                }
                if (chunk[..4].SequenceEqual("IDAT"u8)) data = true;
                offset += size + 12;
                if (chunk[..4].SequenceEqual("IEND"u8)) { ended = size == 0 && offset == bytes.Length; break; }
            }
            if (!data || !ended) throw Invalid();
        }
        else if (mime == "image/jpeg" && extension is ".jpg" or ".jpeg")
        {
            if (bytes.Length < 20 || bytes[0] != 255 || bytes[1] != 216 || bytes[^2] != 255 || bytes[^1] != 217) throw Invalid();
            var offset = 2; var scan = false;
            while (offset + 4 <= bytes.Length)
            {
                if (bytes[offset++] != 255) throw Invalid();
                while (offset < bytes.Length && bytes[offset] == 255) offset++;
                if (offset >= bytes.Length) throw Invalid();
                var marker = bytes[offset++];
                if (offset + 2 > bytes.Length) throw Invalid();
                var length = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(offset, 2));
                if (length < 2 || offset + length > bytes.Length) throw Invalid();
                if (marker is 0xc0 or 0xc1 or 0xc2)
                {
                    if (length < 8) throw Invalid();
                    height = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(offset + 3, 2));
                    width = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(offset + 5, 2));
                }
                if (marker == 0xda) { scan = true; break; }
                offset += length;
            }
            if (!scan) throw Invalid();
        }
        else throw PlantillasApiException.BadRequest("Usa PNG o JPEG con extensión y MIME coincidentes. Se recomienda PNG transparente.");
        if (width < 1 || height < 1 || width > 4096 || height > 4096 || (long)width * height > 8_000_000)
            throw PlantillasApiException.BadRequest("La imagen supera 4096 px por lado u 8 megapíxeles.");
        return (width, height);
    }

    public async Task<Recurso> SaveAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length > MaxBytes) throw PlantillasApiException.BadRequest("La imagen supera 2 MB.");
        using var stream = new MemoryStream(); await file.CopyToAsync(stream, ct);
        var bytes = stream.ToArray(); var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        Validate(bytes, file.ContentType, ext);
        Directory.CreateDirectory(root);
        var name = Guid.NewGuid().ToString("N") + (file.ContentType == "image/png" ? ".png" : ".jpg");
        var uri = "firmas/" + name;
        await File.WriteAllBytesAsync(Resolve(uri), bytes, ct);
        var original = Path.GetFileName(file.FileName.Replace('\\', '/'));
        return new Recurso { NombreOriginal = original.Length > 200 ? original[..200] : original,
            Uri = uri, Mime = file.ContentType, Bytes = bytes.Length, Sha256 = Convert.ToHexString(SHA256.HashData(bytes)), CreadoEn = DateTime.UtcNow };
    }

    public async Task<FirmaImagen> ReadAsync(Recurso resource, CancellationToken ct)
    {
        var path = Resolve(resource.Uri);
        if (!File.Exists(path)) throw PlantillasApiException.Conflict("Falta el recurso de firma. Restaura App_Data; no se emitió el documento.");
        var length = new FileInfo(path).Length;
        if (length != resource.Bytes || length > MaxBytes) throw PlantillasApiException.Conflict("El recurso de firma no coincide con su registro.");
        var bytes = await File.ReadAllBytesAsync(path, ct);
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(resource.Sha256, StringComparison.OrdinalIgnoreCase))
            throw PlantillasApiException.Conflict("La integridad de la firma no es válida.");
        var dimensions = Validate(bytes, resource.Mime, Path.GetExtension(path));
        return new(bytes, resource.Mime, dimensions.Width, dimensions.Height);
    }

    public void Cleanup(Recurso resource) { var path = Resolve(resource.Uri); if (File.Exists(path)) File.Delete(path); }
    private string Resolve(string uri)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(uri, @"^firmas/[a-f0-9]{32}\.(png|jpg)$"))
            throw PlantillasApiException.BadRequest("Referencia de firma no permitida.");
        return Path.Combine(root, uri[7..]);
    }
    private static PlantillasApiException Invalid() => PlantillasApiException.BadRequest("La imagen no contiene una estructura PNG/JPEG válida.");
}
