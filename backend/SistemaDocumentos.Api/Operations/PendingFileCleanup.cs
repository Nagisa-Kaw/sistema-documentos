using System.Text.RegularExpressions;

namespace SistemaDocumentos.Api.Operations;

// Solo temporales de nuestra convención, tras 24 h (preparaciones como máximo 30 minutos).
// Nunca borra recursos finales ni consulta IDs de usuario para construir rutas.
public sealed class PendingFileCleanup(ResourceStorage storage, ILogger<PendingFileCleanup> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                var directory = storage.Resolve("documentos/.pending");
                if (Directory.Exists(directory))
                    foreach (var file in Directory.EnumerateFiles(directory, "*.tmp", SearchOption.TopDirectoryOnly))
                        if (Regex.IsMatch(Path.GetFileName(file), @"^[a-f0-9]{32}\.pdf\.tmp$") && File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.AddHours(-24))
                            File.Delete(storage.Resolve("documentos/.pending/" + Path.GetFileName(file)));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { logger.LogWarning("No se pudieron limpiar temporales ({ErrorType})", e.GetType().Name); }
        } while (await timer.WaitForNextTickAsync(ct));
    }
}
