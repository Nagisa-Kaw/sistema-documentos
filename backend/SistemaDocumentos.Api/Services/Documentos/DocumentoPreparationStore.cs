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
        foreach (var item in preparations.Where(x => x.Value.ExpiraEn <= now))
        {
            preparations.TryRemove(item.Key, out _);
        }
    }
}
