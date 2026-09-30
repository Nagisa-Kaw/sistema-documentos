using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using SistemaDocumentos.Api.Operations;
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
    private readonly ResourceStorage storage;
    private readonly DocumentosOptions options;

    public DocumentoStorage(ResourceStorage storage, IOptions<DocumentosOptions> optionsAccessor)
    {
        options = optionsAccessor.Value;
        this.storage = storage;
        rootPath = storage.RootPath;
        Directory.CreateDirectory(Path.Combine(rootPath, "documentos"));
        Directory.CreateDirectory(Path.Combine(rootPath, "documentos", ".pending"));
    }

    public async Task<PdfPendiente> SavePendingAsync(string folio, string pdfBase64, decimal width, decimal height, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(pdfBase64))
        {
            throw PlantillasApiException.BadRequest("El PDF generado es obligatorio.");
        }

        var separator = pdfBase64.IndexOf(',');
        if (pdfBase64.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && separator >= 0)
        {
            if (!pdfBase64[..separator].Equals("data:application/pdf;base64", StringComparison.OrdinalIgnoreCase))
                throw PlantillasApiException.BadRequest("El MIME del archivo debe ser application/pdf.");
            pdfBase64 = pdfBase64[(separator + 1)..];
        }

        if (pdfBase64.Length > 4 * ((options.MaxPdfBytes + 2) / 3))
            throw PlantillasApiException.BadRequest("El PDF supera el límite permitido.");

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
        PdfEnvelopeValidator.Validate(bytes, width, height);

        var storedName = $"{Guid.NewGuid():N}.pdf";
        var uri = $"documentos/{storedName}";
        var finalPath = Resolve(uri);
        var pendingPath = Resolve($"documentos/.pending/{storedName}.tmp");
        try { await File.WriteAllBytesAsync(pendingPath, bytes, cancellationToken); }
        catch { if (File.Exists(pendingPath)) File.Delete(pendingPath); throw; }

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

    public PdfExistente GetExisting(string uri, string name, string mime, long expectedBytes, string expectedSha)
    {
        var path = Resolve(uri);
        if (!File.Exists(path))
        {
            throw PlantillasApiException.NotFound("El PDF del documento no está disponible en el almacenamiento local.");
        }

        using var stream = File.OpenRead(path);
        if (mime != "application/pdf" || stream.Length != expectedBytes || stream.Length > SistemaDocumentos.Hosting.UploadOptions.PdfBytes ||
            !Convert.ToHexString(SHA256.HashData(stream)).Equals(expectedSha, StringComparison.OrdinalIgnoreCase))
            throw PlantillasApiException.Conflict("La integridad del PDF almacenado cambió. Contacta al administrador.");
        return new PdfExistente(path, SanitizeFileName(name), "application/pdf");
    }

    private string Resolve(string uri) => storage.Resolve(uri);

    private static string SanitizeFileName(string value)
    {
        foreach (var invalid in Path.GetInvalidFileNameChars()) value = value.Replace(invalid, '-');
        return new string(value.Select(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c) ? '-' : c).ToArray());
    }
}
