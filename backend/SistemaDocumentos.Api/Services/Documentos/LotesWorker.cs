using SistemaDocumentos.Api.Security;
using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Documentos;

internal sealed record LoteClaim(Guid LoteId, long RowId, Guid Token, string UserId);

public sealed class LotesWorker(IServiceScopeFactory scopes, IOptions<LotesOptions> options, ILogger<LotesWorker> logger) : BackgroundService
{
    private readonly LotesOptions config = options.Value;
    private volatile bool drain;

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        drain = true;
        if (ExecuteTask is { } task)
            try { await task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken); } catch (Exception e) when (e is TimeoutException or OperationCanceledException) { }
        await base.StopAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.WorkerEnabled) return;
        await Task.WhenAll(Enumerable.Range(0, config.MaxConcurrentRows).Select(_ => LoopAsync(stoppingToken)));
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && !drain)
        {
            try
            {
                LoteClaim? claim;
                await using (var scope = scopes.CreateAsyncScope()) { scope.ServiceProvider.GetRequiredService<InstitutionAccessScope>().ForQueueMaintenance(); claim = await ClaimAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), ct); }
                if (claim is null) { await SweepAsync(ct); await Task.Delay(TimeSpan.FromSeconds(config.PollSeconds), ct); continue; }
                try { await ProcessAsync(claim, ct); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
                catch (Exception ex)
                {
                    logger.LogWarning("Lote {Lote} fila {Row}: intento fallido ({Tipo}); sin datos personales", claim.LoteId, claim.RowId, ex.GetType().Name);
                    await FailAsync(claim, ex, ct);
                }
                await ReconcileAsync(claim.LoteId, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                logger.LogError("Worker de lotes: {Tipo}. Reintentará consultar la cola persistida", ex.GetType().Name);
                await Task.Delay(TimeSpan.FromSeconds(config.PollSeconds), ct);
            }
        }
    }

    private async Task<LoteClaim?> ClaimAsync(ApplicationDbContext db, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        // Una asignación por lote, round-robin. La BD arbitra entre instancias.
        var lots = await db.Lotes.FromSqlInterpolated(db.SelectSql($@"SELECT l.* FROM `Lote` l WHERE l.`Estado`='Procesando'
            AND EXISTS (SELECT 1 FROM `LoteDetalle` d WHERE d.`LoteId`=l.`Id` AND d.`DocumentoId` IS NULL
            AND ((d.`Estado`='Pendiente' AND (d.`ProximoIntentoEn` IS NULL OR d.`ProximoIntentoEn`<={now}))
            OR (d.`Estado`='Procesando' AND (d.`LeaseHasta` IS NULL OR d.`LeaseHasta`<={now}))))
            ORDER BY COALESCE(l.`UltimaAsignacionEn`,l.`CreadoEn`),l.`Id` LIMIT 1 FOR UPDATE SKIP LOCKED")).ToListAsync(ct);
        var lot = lots.SingleOrDefault(); if (lot is null) return null;
        var active = await db.LoteDetalles.Where(x => x.Estado == "Procesando" && x.LeaseHasta > now && x.DocumentoId == null).Select(x => x.LoteId).Distinct().ToListAsync(ct);
        if (active.Count >= config.MaxConcurrentLots && !active.Contains(lot.Id)) return null;
        var row = (await db.LoteDetalles.FromSqlInterpolated(db.SelectSql($@"SELECT * FROM `LoteDetalle` WHERE `LoteId`={lot.Id} AND `DocumentoId` IS NULL
            AND ((`Estado`='Pendiente' AND (`ProximoIntentoEn` IS NULL OR `ProximoIntentoEn`<={now})) OR (`Estado`='Procesando' AND (`LeaseHasta` IS NULL OR `LeaseHasta`<={now})))
            ORDER BY `Fila` LIMIT 1 FOR UPDATE SKIP LOCKED")).ToListAsync(ct)).SingleOrDefault();
        if (row is null) return null;
        row.ProcesamientoToken = Guid.NewGuid(); row.LeaseHasta = now.AddSeconds(config.LeaseSeconds); row.Estado = "Procesando";
        row.Intentos++; row.IniciadoEn ??= now; row.Error = null; lot.UltimaAsignacionEn = now;
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return new(lot.Id, row.Id, row.ProcesamientoToken.Value, lot.CreadoPorUsuarioId);
    }

    private async Task ProcessAsync(LoteClaim claim, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var provider = scope.ServiceProvider; provider.GetRequiredService<LoteExecutionActor>().UserId = claim.UserId;
        var db = provider.GetRequiredService<ApplicationDbContext>();
        await provider.GetRequiredService<InstitutionAccessScope>().LoadAsync(db, claim.UserId, ct);
        if (!provider.GetRequiredService<InstitutionAccessScope>().Allowed) throw new PlantillasApiException(403, "Acceso institucional denegado", "El propietario del lote requiere una institución activa o acceso global explícito.");
        var documents = provider.GetRequiredService<DocumentosService>();
        DocumentoPreparation preparation;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            var row = await LockedRowAsync(db, claim, ct); if (row.DocumentoId.HasValue) return;
            var lot = await db.Lotes.AsNoTracking().SingleAsync(x => x.Id == claim.LoteId, ct);
            if (lot.Estado is "Cancelado" or "Pausado")
            {
                row.Estado = lot.Estado == "Cancelado" ? "Cancelado" : "Pendiente";
                row.ProcesamientoToken = null; row.LeaseHasta = null;
                await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return;
            }
            preparation = ReadPreparation(row.PreparacionJson)!;
            if (preparation is null || preparation.ExpiraEn <= DateTime.UtcNow)
            {
                var values = JsonSerializer.Deserialize<Dictionary<string, string?>>(row.ValoresJson) ?? [];
                var fresh = await documents.PrepareCoreAsync(new PrepararDocumentoRequest(lot.PublicacionPlantillaId,
                    values.ToDictionary(x => x.Key, x => JsonSerializer.SerializeToElement(x.Value)), null), ct);
                preparation = fresh.Preparation; row.PreparacionJson = JsonSerializer.Serialize(preparation);
            }
            row.LeaseHasta = DateTime.UtcNow.AddSeconds(config.LeaseSeconds);
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        db.ChangeTracker.Clear(); LoteDetalle? locked = null;
        await documents.GeneratePreparedAsync(preparation, ct, async token =>
        {
            // Lock de fila durante la transacción oficial. Un lease vencido no permite
            // robar una fila que otra instancia esté confirmando.
            locked = await LockedRowAsync(db, claim, token); return locked.DocumentoId;
        }, document =>
        {
            locked!.DocumentoId = document.Id; locked.Estado = "Exitoso"; locked.Error = null; locked.Reintentable = false;
            locked.PreparacionJson = null; locked.ProcesamientoToken = null; locked.LeaseHasta = null; locked.FinalizadoEn = DateTime.UtcNow;
        });
    }

    private static DocumentoPreparation? ReadPreparation(string? json)
    {
        if (json is null) return null;
        using var document = JsonDocument.Parse(json);
        return document.RootElement.TryGetProperty("Preparation", out var legacy)
            ? legacy.Deserialize<DocumentoPreparation>() : document.RootElement.Deserialize<DocumentoPreparation>();
    }

    private static async Task<LoteDetalle> LockedRowAsync(ApplicationDbContext db, LoteClaim claim, CancellationToken ct)
    {
        var row = (await db.LoteDetalles.FromSqlInterpolated(db.SelectSql($"SELECT * FROM `LoteDetalle` WHERE `Id`={claim.RowId} FOR UPDATE")).ToListAsync(ct)).Single();
        if (!row.DocumentoId.HasValue && (row.ProcesamientoToken != claim.Token || row.Estado != "Procesando"))
            throw PlantillasApiException.Conflict("La reserva de procesamiento ya no pertenece a este worker.");
        return row;
    }

    private async Task FailAsync(LoteClaim claim, Exception ex, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope(); scope.ServiceProvider.GetRequiredService<InstitutionAccessScope>().ForQueueMaintenance(); var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var row = (await db.LoteDetalles.FromSqlInterpolated(db.SelectSql($"SELECT * FROM `LoteDetalle` WHERE `Id`={claim.RowId} FOR UPDATE")).ToListAsync(ct)).Single();
        // Respuesta perdida después del commit: nunca convertir éxito en error.
        if (row.DocumentoId.HasValue || row.ProcesamientoToken != claim.Token) return;
        var retryable = ex is not PlantillasApiException error || error.StatusCode is 429 or 503 or 504;
        var lot = await db.Lotes.AsNoTracking().SingleAsync(x => x.Id == claim.LoteId, ct);
        row.Reintentable = retryable;
        row.Estado = lot.Estado == "Cancelado" ? "Cancelado" : retryable && row.Intentos < config.MaxAttempts ? "Pendiente" : "Fallido";
        row.Error = retryable ? "Fallo temporal de procesamiento. El servidor reintenta de forma acotada; puedes reintentar después." :
            ex is PlantillasApiException api ? api.Message[..Math.Min(api.Message.Length, 2000)] : "Error de configuración. Revisa la publicación y los permisos.";
        row.ProximoIntentoEn = DateTime.UtcNow.AddSeconds(Math.Min(60, 5 * row.Intentos)); row.ProcesamientoToken = null; row.LeaseHasta = null;
        if (row.Estado is "Fallido" or "Cancelado") row.FinalizadoEn = DateTime.UtcNow;
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    private async Task ReconcileAsync(Guid id, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope(); scope.ServiceProvider.GetRequiredService<InstitutionAccessScope>().ForQueueMaintenance(); var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var lot = (await db.Lotes.FromSqlInterpolated(db.SelectSql($"SELECT * FROM `Lote` WHERE `Id`={id} FOR UPDATE")).ToListAsync(ct)).Single();
        if (lot.Estado != "Procesando" || await db.LoteDetalles.AnyAsync(x => x.LoteId == id && (x.Estado == "Pendiente" || x.Estado == "Procesando"), ct)) return;
        var success = await db.LoteDetalles.CountAsync(x => x.LoteId == id && x.Estado == "Exitoso", ct);
        var total = await db.LoteDetalles.CountAsync(x => x.LoteId == id, ct);
        lot.Estado = success == total ? "Completado" : success == 0 ? "Fallido" : "CompletadoConErrores"; lot.FinalizadoEn = DateTime.UtcNow;
        db.Bitacoras.Add(new SistemaDocumentos.Api.Models.Firmantes.Bitacora { UsuarioId = lot.CreadoPorUsuarioId, Entidad = "Lote", EntidadId = id.ToString(),
            Accion = "LoteFinalizado", CreadoEn = DateTime.UtcNow, DatosNuevos = JsonSerializer.Serialize(new { Total = total, Generados = success, lot.Estado }) });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        logger.LogInformation("Lote {Lote} terminado: {Generados}/{Total}, {Estado}", id, success, total, lot.Estado);
    }

    private async Task SweepAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope(); scope.ServiceProvider.GetRequiredService<InstitutionAccessScope>().ForQueueMaintenance(); var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(); var now = DateTime.UtcNow;
        await db.LoteDetalles.Where(x => x.Lote.Estado == "Cancelado" && x.Estado == "Procesando" && x.DocumentoId == null && (x.LeaseHasta == null || x.LeaseHasta <= now))
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.Estado, "Cancelado").SetProperty(x => x.FinalizadoEn, now).SetProperty(x => x.ProcesamientoToken, (Guid?)null).SetProperty(x => x.LeaseHasta, (DateTime?)null), ct);
        var terminal = await db.Lotes.AsNoTracking().Where(x => x.Estado == "Procesando" && !x.Detalles.Any(d => d.Estado == "Pendiente" || d.Estado == "Procesando")).Select(x => x.Id).Take(20).ToListAsync(ct);
        foreach (var id in terminal) await ReconcileAsync(id, ct);
    }
}
