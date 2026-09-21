using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Documentos;

public sealed record LotePreparacionGuardada(DocumentoPreparadoDto Dto, DocumentoPreparation Preparation);

public sealed class LotesService(ApplicationDbContext db, CurrentUserAccessor currentUser,
    ExcelImportStore imports, DocumentosService documents)
{
    public async Task<LotePreview> PreviewAsync(LoteMapeoRequest request, CancellationToken ct)
    {
        var user = await currentUser.GetRequiredUserIdAsync(ct);
        var sheet = imports.Get(request.ImportacionId, user).Hojas.FirstOrDefault(x => x.Nombre == request.Hoja)
            ?? throw PlantillasApiException.BadRequest("Selecciona una hoja del archivo cargado.");
        var publication = (await documents.GetPublicationsAsync(ct)).FirstOrDefault(x => x.Id == request.PublicacionPlantillaId)
            ?? throw PlantillasApiException.BadRequest("Selecciona una publicación activa.");
        return LoteValidator.Preview(sheet, publication, request.Mapeo);
    }

    public async Task<LoteDto> CreateAsync(LoteCrearRequest request, CancellationToken ct)
    {
        if (request.Idempotencia == Guid.Empty) throw PlantillasApiException.BadRequest("Falta el identificador de idempotencia.");
        var user = await currentUser.GetRequiredUserIdAsync(ct);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            request.Configuracion.ImportacionId, request.Configuracion.Hoja, request.Configuracion.PublicacionPlantillaId,
            Mapeo = request.Configuracion.Mapeo.OrderBy(x => x.Key).ToArray(), request.SoloValidas
        }))));
        var existing = await db.Lotes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.Idempotencia, ct);
        if (existing is not null) return await ExistingAsync(existing, user, hash, ct);
        LotePreview preview;
        try { preview = await PreviewAsync(request.Configuracion, ct); }
        catch (PlantillasApiException ex) when (ex.StatusCode == StatusCodes.Status404NotFound)
        {
            // Otra petición puede confirmar y retirar la importación mientras esta espera.
            existing = await db.Lotes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.Idempotencia, ct);
            if (existing is null) throw;
            return await ExistingAsync(existing, user, hash, ct);
        }
        if (preview.Validas == 0) throw PlantillasApiException.BadRequest("No hay filas válidas para generar.");
        if (preview.Invalidas > 0 && !request.SoloValidas)
            throw PlantillasApiException.BadRequest("Corrige el Excel o confirma expresamente generar solo las filas válidas.");
        var lot = new Lote
        {
            Id = request.Idempotencia, PublicacionPlantillaId = request.Configuracion.PublicacionPlantillaId,
            CreadoPorUsuarioId = user, CreadoEn = DateTime.UtcNow, SolicitudHash = hash,
            Detalles = preview.Filas.Select(row => new LoteDetalle
            {
                Fila = row.Fila, ValoresJson = JsonSerializer.Serialize(row.Valores),
                Estado = row.Errores.Count == 0 ? "Pendiente" : "Invalido",
                Error = row.Errores.Count == 0 ? null : Limit(string.Join("; ", row.Errores.Select(e => $"{e.Columna} / {e.Variable}: {e.Motivo}")))
            }).ToList()
        };
        db.Lotes.Add(lot);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            existing = await db.Lotes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.Idempotencia, ct);
            if (existing is null) throw;
            return await ExistingAsync(existing, user, hash, ct);
        }
        imports.Remove(request.Configuracion.ImportacionId, user);
        return await GetAsync(lot.Id, ct);
    }

    private async Task<LoteDto> ExistingAsync(Lote lot, string user, string hash, CancellationToken ct)
    {
        if (lot.CreadoPorUsuarioId != user) throw PlantillasApiException.NotFound("El lote no existe.");
        if (lot.SolicitudHash != hash) throw PlantillasApiException.Conflict("Ese identificador ya fue usado con otra configuración.");
        return await GetAsync(lot.Id, ct);
    }

    public async Task<IReadOnlyList<LoteDto>> ListAsync(CancellationToken ct)
    {
        var user = await currentUser.GetRequiredUserIdAsync(ct);
        return (await Query().Where(x => x.CreadoPorUsuarioId == user).OrderByDescending(x => x.CreadoEn).Take(20).ToListAsync(ct))
            .Select(Map).ToList();
    }

    public async Task<LoteDto> GetAsync(Guid id, CancellationToken ct) => Map(await ReadOwnedAsync(id, ct));

    public async Task<Lote> ReadOwnedAsync(Guid id, CancellationToken ct)
    {
        var user = await currentUser.GetRequiredUserIdAsync(ct);
        return await Query().SingleOrDefaultAsync(x => x.Id == id && x.CreadoPorUsuarioId == user, ct)
            ?? throw PlantillasApiException.NotFound("El lote no existe.");
    }

    private IQueryable<Lote> Query() => db.Lotes.AsNoTracking()
        .Include(x => x.CreadoPorUsuario)
        .Include(x => x.PublicacionPlantilla).ThenInclude(x => x.PlantillaVersion).ThenInclude(x => x.Plantilla)
        .Include(x => x.Detalles).ThenInclude(x => x.Documento).ThenInclude(x => x!.Emision);

    private async Task<Lote> LockAsync(Guid id, CancellationToken ct)
    {
        var user = await currentUser.GetRequiredUserIdAsync(ct);
        // Serializa preparación, confirmación y reintentos del mismo lote, incluso entre procesos.
        var lot = (await db.Lotes.FromSqlInterpolated($"SELECT * FROM `Lote` WHERE `Id` = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
        if (lot is null || lot.CreadoPorUsuarioId != user) throw PlantillasApiException.NotFound("El lote no existe.");
        // FOR UPDATE también en detalles: una lectura normal bajo REPEATABLE READ
        // podría usar un snapshot anterior a la espera del bloqueo del encabezado.
        lot.Detalles = await db.LoteDetalles.FromSqlInterpolated(
            $"SELECT * FROM `LoteDetalle` WHERE `LoteId` = {id} FOR UPDATE").ToListAsync(ct);
        return lot;
    }

    public async Task<LotePreparacionDto> PrepareRowAsync(Guid id, int number, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var lot = await LockAsync(id, ct);
        var row = FindRow(lot, number);
        if (row.DocumentoId.HasValue) return new(null, row.DocumentoId);
        if (row.Estado is "Invalido" or "Fallido") throw PlantillasApiException.Conflict("La fila no está pendiente. Revisa sus errores.");
        if (row.PreparacionJson is null)
        {
            var values = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(row.ValoresJson)!;
            var (dto, preparation) = await documents.PrepareCoreAsync(new(lot.PublicacionPlantillaId, values, null), ct);
            row.PreparacionJson = JsonSerializer.Serialize(new LotePreparacionGuardada(dto, preparation));
        }
        row.Estado = "Procesando";
        lot.Estado = "Procesando";
        lot.IniciadoEn ??= DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(JsonSerializer.Deserialize<LotePreparacionGuardada>(row.PreparacionJson)!.Dto, null);
    }

    public async Task<DocumentoDto> ConfirmRowAsync(Guid id, int number, LoteConfirmarFilaRequest request, CancellationToken ct)
    {
        var snapshot = await ReadOwnedAsync(id, ct);
        var source = FindRow(snapshot, number);
        if (source.DocumentoId.HasValue) return await documents.GetAsync(source.DocumentoId.Value, true, ct);
        if (source.PreparacionJson is null) throw PlantillasApiException.Conflict("Prepara la fila antes de confirmar su PDF.");
        var preparation = JsonSerializer.Deserialize<LotePreparacionGuardada>(source.PreparacionJson)!;
        Lote? locked = null;
        LoteDetalle? row = null;
        return await documents.GeneratePreparedAsync(preparation.Preparation, request.PdfBase64, ct,
            async token =>
            {
                locked = await LockAsync(id, token);
                row = FindRow(locked, number);
                if (row.DocumentoId.HasValue) return row.DocumentoId;
                if (row.Estado != "Procesando" || preparation.Preparation.Id != request.PreparacionId ||
                    JsonSerializer.Deserialize<LotePreparacionGuardada>(row.PreparacionJson!)!.Preparation.Id != request.PreparacionId)
                    throw PlantillasApiException.Conflict("La preparación no corresponde a esta fila activa.");
                return null;
            }, document =>
            {
                row!.DocumentoId = document.Id;
                row.Estado = "Exitoso";
                row.Error = null;
                row.PreparacionJson = null;
                UpdateState(locked!);
            });
    }

    public async Task<LoteDto> FailRowAsync(Guid id, int number, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var lot = await LockAsync(id, ct);
        var row = FindRow(lot, number);
        if (!row.DocumentoId.HasValue && row.Estado != "Invalido")
        {
            row.Estado = "Fallido";
            row.Error = "No se pudo completar el renderizado de esta fila. Puedes reintentar sin duplicar documentos confirmados.";
            UpdateState(lot);
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<LoteDto> RetryAsync(Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var lot = await LockAsync(id, ct);
        foreach (var row in lot.Detalles.Where(x => x.Estado == "Fallido" && !x.DocumentoId.HasValue))
        { row.Estado = "Pendiente"; row.Error = null; }
        UpdateState(lot);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    private static LoteDetalle FindRow(Lote lot, int number) => lot.Detalles.SingleOrDefault(x => x.Fila == number)
        ?? throw PlantillasApiException.NotFound("La fila no existe en este lote.");

    private static void UpdateState(Lote lot)
    {
        if (lot.Detalles.Any(x => x.Estado is "Pendiente" or "Procesando"))
        { lot.Estado = lot.IniciadoEn.HasValue ? "Procesando" : "Preparado"; lot.FinalizadoEn = null; return; }
        var successes = lot.Detalles.Count(x => x.Estado == "Exitoso");
        lot.Estado = successes == lot.Detalles.Count ? "Completado" : successes == 0 ? "Fallido" : "CompletadoConErrores";
        // Reconsultar/reintentar un lote terminado no debe modificar su duración histórica.
        lot.FinalizadoEn ??= DateTime.UtcNow;
    }

    private static LoteDto Map(Lote lot) => new(lot.Id, lot.PublicacionPlantilla.PlantillaVersion.Plantilla.Nombre,
        lot.PublicacionPlantilla.PlantillaVersion.Numero, lot.CreadoPorUsuario.UserName ?? "Usuario", lot.CreadoEn,
        lot.IniciadoEn, lot.FinalizadoEn, lot.Estado, lot.Detalles.Count,
        lot.Detalles.Count(x => x.Estado == "Exitoso"), lot.Detalles.Count(x => x.Estado is "Fallido" or "Invalido"),
        lot.Detalles.OrderBy(x => x.Fila).Select(row => new LoteFilaDto(row.Fila,
            JsonSerializer.Deserialize<Dictionary<string, string?>>(row.ValoresJson)!.GetValueOrDefault("NOMBRE") ?? "—",
            row.Estado, row.Error, row.DocumentoId, row.Documento?.Emision.Folio)).ToArray());

    private static string Limit(string text) => text.Length <= 2000 ? text : text[..2000];
}
