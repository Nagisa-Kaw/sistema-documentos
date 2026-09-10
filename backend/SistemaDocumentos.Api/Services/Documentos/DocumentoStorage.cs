using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Documentos;

public sealed record PdfPendiente(
    string NombreOriginal,
    string Uri,
    string RutaTemporal,
    string RutaFinal,
    long Bytes,
    string Sha256);

public sealed record PdfExistente(string Ruta, string Nombre, string Mime);

public sealed class DocumentoStorage
{
    private readonly string rootPath;
    private readonly DocumentosOptions options;

    public DocumentoStorage(IHostEnvironment environment, IOptions<DocumentosOptions> optionsAccessor)
    {
        options = optionsAccessor.Value;
        rootPath = Path.GetFullPath(Path.IsPathRooted(options.StoragePath)
            ? options.StoragePath
            : Path.Combine(environment.ContentRootPath, options.StoragePath));
        Directory.CreateDirectory(Path.Combine(rootPath, "documentos"));
        Directory.CreateDirectory(Path.Combine(rootPath, "documentos", ".pending"));
    }

    public async Task<PdfPendiente> SavePendingAsync(string folio, string pdfBase64, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(pdfBase64))
        {
            throw PlantillasApiException.BadRequest("El PDF generado es obligatorio.");
        }

        var separator = pdfBase64.IndexOf(',');
        if (pdfBase64.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && separator >= 0)
        {
            pdfBase64 = pdfBase64[(separator + 1)..];
        }

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(pdfBase64);
        }
        catch (FormatException)
        {
            throw PlantillasApiException.BadRequest("El contenido recibido no es un PDF Base64 válido.");
        }

        if (bytes.Length < 5 || !bytes.AsSpan(0, 5).SequenceEqual("%PDF-"u8))
        {
            throw PlantillasApiException.BadRequest("El archivo recibido no tiene una cabecera PDF válida.");
        }

        if (bytes.LongLength > options.MaxPdfBytes)
        {
            throw PlantillasApiException.BadRequest($"El PDF supera el límite de {options.MaxPdfBytes / 1024 / 1024} MB.");
        }

        var storedName = $"{Guid.NewGuid():N}.pdf";
        var uri = $"documentos/{storedName}";
        var finalPath = Resolve(uri);
        var pendingPath = Resolve($"documentos/.pending/{storedName}.tmp");
        await File.WriteAllBytesAsync(pendingPath, bytes, cancellationToken);

        return new PdfPendiente(
            $"{SanitizeFileName(folio)}.pdf",
            uri,
            pendingPath,
            finalPath,
            bytes.LongLength,
            Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
    }

    public void Promote(PdfPendiente pending)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(pending.RutaFinal)!);
        File.Move(pending.RutaTemporal, pending.RutaFinal, false);
    }

    public void Cleanup(PdfPendiente pending)
    {
        if (File.Exists(pending.RutaTemporal)) File.Delete(pending.RutaTemporal);
        if (File.Exists(pending.RutaFinal)) File.Delete(pending.RutaFinal);
    }

    public PdfExistente GetExisting(string uri, string name, string mime)
    {
        var path = Resolve(uri);
        if (!File.Exists(path))
        {
            throw PlantillasApiException.NotFound("El PDF del documento no está disponible en el almacenamiento local.");
        }

        return new PdfExistente(path, name, mime);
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

    private static string SanitizeFileName(string value)
    {
        foreach (var invalid in Path.GetInvalidFileNameChars()) value = value.Replace(invalid, '-');
        return value;
    }
}
