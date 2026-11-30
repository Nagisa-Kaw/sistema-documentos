using System.ComponentModel.DataAnnotations;

namespace SistemaDocumentos.Api.Services.Exportaciones;

public sealed class ExportOptions
{
    [Range(1, 2)] public int MaxConcurrency { get; set; } = 1;
    [Range(1, 600)] public int TimeoutSeconds { get; set; } = 180;
    [Range(1000, 10000)] public int MaxRows { get; set; } = 2000;
    [Range(1000, 10000)] public int MaxCombinedPages { get; set; } = 2000;
    [Range(1, 512)] public int MaxCombinedInputMb { get; set; } = 512;
    [Range(1, 1024)] public int MaxArchiveMb { get; set; } = 1024;
    [Range(1, 20)] public int MaxImagePages { get; set; } = 10;
    [Range(1000000, 20000000)] public int MaxPagePixels { get; set; } = 12000000;
    public const int Dpi = 150;
}

public sealed class ExportCapacity(Microsoft.Extensions.Options.IOptions<ExportOptions> options)
{
    private readonly SemaphoreSlim slots = new(options.Value.MaxConcurrency);
    public async Task<IDisposable> EnterAsync(CancellationToken ct)
    {
        if (!await slots.WaitAsync(0, ct))
            throw new Services.Plantillas.PlantillasApiException(429, "Exportaciones ocupadas", "Hay otra exportación en curso. Espera un momento y reintenta.");
        return new Lease(slots);
    }
    private sealed class Lease(SemaphoreSlim slots) : IDisposable
    {
        private bool released;
        public void Dispose() { if (!released) { released = true; slots.Release(); } }
    }
}
