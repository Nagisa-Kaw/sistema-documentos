using System.Collections.Concurrent;

namespace SistemaDocumentos.Api.Services.Documentos;

public sealed record ValorDocumentoPreparado(long VariableId, string Clave, string Tipo, string? Valor);

public sealed record DocumentoPreparation(
    Guid Id,
    long PublicacionPlantillaId,
    long PlantillaVersionId,
    string CreadoPorUsuarioId,
    string Folio,
    string CodigoValidacion,
    string TokenQr,
    string UrlValidacion,
    DateTime CreadoEn,
    DateTime? VenceEl,
    IReadOnlyList<ValorDocumentoPreparado> Valores,
    DateTime ExpiraEn,
    IReadOnlyList<SistemaDocumentos.Api.Services.Firmantes.FirmaPreparada>? Firmas = null);

public sealed class DocumentoPreparationStore
{
    private readonly ConcurrentDictionary<Guid, DocumentoPreparation> preparations = new();
    private readonly ConcurrentDictionary<Guid, GenerationLease> generations = new();

    // Confirmación serializada por preparación; fallo conserva preparación, éxito permite replay.
    public async Task<GenerationLease> AcquireAsync(Guid id, string userId, CancellationToken ct)
    {
        RemoveExpired();
        if (!preparations.TryGetValue(id, out var prepared) || prepared.CreadoPorUsuarioId != userId)
            throw Plantillas.PlantillasApiException.NotFound("La preparación no existe para esta sesión o expiró.");
        var lease = generations.GetOrAdd(id, _ => new GenerationLease(prepared));
        await lease.Gate.WaitAsync(ct);
        if (lease.DocumentId is null && prepared.ExpiraEn <= DateTime.UtcNow) { lease.Gate.Release(); throw Plantillas.PlantillasApiException.Conflict("La preparación expiró."); }
        return lease;
    }
    public sealed class GenerationLease(DocumentoPreparation preparation)
    {
        public SemaphoreSlim Gate { get; } = new(1);
        public DocumentoPreparation Preparation { get; } = preparation;
        public long? DocumentId { get; set; }
    }

    public void Save(DocumentoPreparation preparation)
    {
        RemoveExpired();
        preparations[preparation.Id] = preparation;
    }

    public DocumentoPreparation Take(Guid id, string userId)
    {
        RemoveExpired();
        if (!preparations.TryGetValue(id, out var owned) || owned.CreadoPorUsuarioId != userId || !preparations.TryRemove(id, out var preparation))
        {
            throw Plantillas.PlantillasApiException.NotFound("La preparación no existe, ya fue utilizada o expiró. Vuelve a preparar el documento.");
        }

        return preparation;
    }

    private void RemoveExpired()
    {
        var now = DateTime.UtcNow;
        foreach (var item in preparations.Where(x => x.Value.ExpiraEn <= now && (!generations.TryGetValue(x.Key, out var g) || g.DocumentId is null) || x.Value.CreadoEn <= now.AddHours(-8)))
        {
            preparations.TryRemove(item.Key, out _);
            generations.TryRemove(item.Key, out _);
        }
    }
}
