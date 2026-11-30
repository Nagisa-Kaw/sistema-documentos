using System.ComponentModel.DataAnnotations;

namespace SistemaDocumentos.Api.Services.Documentos;

public sealed class LotesOptions
{
    [Range(1000, 10000)] public int MaxRows { get; set; } = 2000;
    [Range(1, 4)] public int MaxConcurrentRows { get; set; } = 2;
    [Range(1, 4)] public int MaxConcurrentLots { get; set; } = 2;
    [Range(2, 30)] public int PollSeconds { get; set; } = 3;
    [Range(120, 900)] public int LeaseSeconds { get; set; } = 180;
    [Range(1, 5)] public int MaxAttempts { get; set; } = 3;
    public bool WorkerEnabled { get; set; } = true;
}

// Solo el worker establece este actor en su scope; no hay endpoint que lo reciba.
public sealed class LoteExecutionActor
{
    internal string? UserId { get; set; }
}
