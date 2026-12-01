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
        var sheet = imports.Get(request.ImportacionId, await currentUser.GetCacheOwnerAsync(ct)).Hojas.FirstOrDefault(x => x.Nombre == request.Hoja)
            ?? throw PlantillasApiException.BadRequest("Selecciona una hoja del archivo cargado.");
        var publication = (await documents.GetPublicationsAsync(ct)).FirstOrDefault(x => x.Id == request.PublicacionPlantillaId)
            ?? throw PlantillasApiException.BadRequest("Selecciona una publicación activa.");
        await documents.ValidatePreviewBindingsAsync(publication.Id, ct);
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
        catch (PlantillasApiException ex) when (ex.StatusCode == 404)
        {
            existing = await db.Lotes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.Idempotencia, ct);
            if (existing is null) throw;
            return await ExistingAsync(existing, user, hash, ct);
        }
        if (preview.Validas == 0) throw PlantillasApiException.BadRequest("No hay filas válidas para generar.");
        if (preview.Invalidas > 0 && !request.SoloValidas) throw PlantillasApiException.BadRequest("Corrige el archivo o confirma generar solo las filas válidas.");
        var input = imports.Get(request.Configuracion.ImportacionId, await currentUser.GetCacheOwnerAsync(ct));
        var lot = new Lote
        {
            Id = request.Idempotencia, PublicacionPlantillaId = request.Configuracion.PublicacionPlantillaId,
            CreadoPorUsuarioId = user, CreadoEn = DateTime.UtcNow, SolicitudHash = hash,
            ArchivoNombre = input.ArchivoNombre, ArchivoSha256 = input.ArchivoSha256, ArchivoBytes = input.ArchivoBytes,
            Detalles = preview.Filas.Select(row => new LoteDetalle
            {
                Fila = row.Fila, ValoresJson = JsonSerializer.Serialize(row.Valores),
                Estado = row.Errores.Count == 0 ? "Pendiente" : "Invalido",
                Error = row.Errores.Count == 0 ? null : Limit(string.Join("; ", row.Errores.Select(e => $"{e.Columna} / {e.Variable}: {e.Motivo}")))
            }).ToList()
        };
        db.Lotes.Add(lot); Audit(lot, "LoteImportado");
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear(); existing = await db.Lotes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.Idempotencia, ct);
            if (existing is null) throw;
            return await ExistingAsync(existing, user, hash, ct);
        }
        imports.Remove(request.Configuracion.ImportacionId, await currentUser.GetCacheOwnerAsync(ct)); return await GetAsync(lot.Id, ct);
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
        var ids = await db.Lotes.AsNoTracking().Where(x => x.CreadoPorUsuarioId == user).OrderByDescending(x => x.CreadoEn).Take(20).Select(x => x.Id).ToListAsync(ct);
        var result = new List<LoteDto>(); foreach (var id in ids) result.Add(await GetAsync(id, ct, 1, 0)); return result;
    }

    public async Task<LoteDto> GetAsync(Guid id, CancellationToken ct, int page = 1, int size = 25)
    {
        var user = await currentUser.GetRequiredUserIdAsync(ct);
        var lot = await db.Lotes.AsNoTracking().Include(x => x.PublicacionPlantilla).ThenInclude(x => x.PlantillaVersion).ThenInclude(x => x.Plantilla)
            .SingleOrDefaultAsync(x => x.Id == id && x.CreadoPorUsuarioId == user, ct) ?? throw PlantillasApiException.NotFound("El lote no existe.");
        var counts = await db.LoteDetalles.AsNoTracking().Where(x => x.LoteId == id).GroupBy(x => x.Estado).Select(g => new { State = g.Key, Count = g.Count() }).ToListAsync(ct);
        int Count(string state) => counts.FirstOrDefault(x => x.State == state)?.Count ?? 0;
        var total = counts.Sum(x => x.Count); size = Math.Clamp(size, 0, 100); page = Math.Clamp(page, 1, Math.Max(1, (total + Math.Max(size, 1) - 1) / Math.Max(size, 1)));
        var retry = await db.LoteDetalles.CountAsync(x => x.LoteId == id && x.Estado == "Fallido" && x.Reintentable, ct);
        List<LoteDetalle> rows = size == 0 ? [] : await db.LoteDetalles.AsNoTracking().Where(x => x.LoteId == id).OrderBy(x => x.Fila)
            .Skip((page - 1) * size).Take(size).Include(x => x.Documento).ThenInclude(x => x!.Emision).ToListAsync(ct);
        var version = lot.PublicacionPlantilla.PlantillaVersion;
        return new(id, version.Plantilla.Nombre, version.Numero, "Mi cuenta", lot.CreadoEn, lot.IniciadoEn, lot.FinalizadoEn, lot.Estado, total,
            Count("Exitoso"), Count("Fallido") + Count("Invalido"), rows.Select(row =>
            {
                var values = JsonSerializer.Deserialize<Dictionary<string, string?>>(row.ValoresJson) ?? [];
                return new LoteFilaDto(row.Fila, values.GetValueOrDefault("NOMBRE") ?? "â€”", row.Estado, row.Error, row.DocumentoId, row.Documento?.Emision.Folio);
            }).ToList())
        {
            Pendientes = Count("Pendiente"), Procesando = Count("Procesando"), Canceladas = Count("Cancelado"), Reintentables = retry,
            Porcentaje = total == 0 ? 0 : 100.0 * (Count("Exitoso") + Count("Fallido") + Count("Invalido") + Count("Cancelado")) / total,
            Pagina = page, Paginas = size == 0 ? 0 : (total + size - 1) / size
        };
    }

    public async Task<Lote> ReadOwnedAsync(Guid id, CancellationToken ct)
    {
        var user = await currentUser.GetRequiredUserIdAsync(ct);
        return await db.Lotes.AsNoTracking().Include(x => x.Detalles).SingleOrDefaultAsync(x => x.Id == id && x.CreadoPorUsuarioId == user, ct)
            ?? throw PlantillasApiException.NotFound("El lote no existe.");
    }

    public async Task<LoteDto> ControlAsync(Guid id, string action, CancellationToken ct)
    {
        var user = await currentUser.GetRequiredUserIdAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var lot = (await db.Lotes.FromSqlInterpolated(db.SelectSql($"SELECT * FROM `Lote` WHERE `Id`={id} FOR UPDATE")).ToListAsync(ct)).SingleOrDefault();
        if (lot is null || lot.CreadoPorUsuarioId != user) throw PlantillasApiException.NotFound("El lote no existe.");
        var now = DateTime.UtcNow;
        switch (action)
        {
            case "iniciar": case "reanudar":
                if (lot.Estado is not ("Preparado" or "Pausado" or "Procesando")) throw PlantillasApiException.Conflict("El lote ya terminó; usa Reintentar para errores recuperables.");
                if (lot.Estado != "Procesando") { lot.Estado = "Procesando"; lot.IniciadoEn ??= now; lot.FinalizadoEn = null; Audit(lot, action == "iniciar" ? "LoteIniciado" : "LoteReanudado"); }
                break;
            case "pausar":
                if (lot.Estado is not ("Procesando" or "Pausado")) throw PlantillasApiException.Conflict("Solo se pausa un lote en proceso.");
                if (lot.Estado != "Pausado") { lot.Estado = "Pausado"; Audit(lot, "LotePausado"); }
                break;
            case "cancelar":
                if (lot.Estado is not ("Preparado" or "Procesando" or "Pausado" or "Cancelado")) throw PlantillasApiException.Conflict("El lote ya terminó.");
                if (lot.Estado != "Cancelado") { lot.Estado = "Cancelado"; lot.FinalizadoEn = now; Audit(lot, "LoteCancelado"); }
                await db.LoteDetalles.Where(x => x.LoteId == id && x.DocumentoId == null && (x.Estado == "Pendiente" || (x.Estado == "Procesando" && x.LeaseHasta <= now)))
                    .ExecuteUpdateAsync(set => set.SetProperty(x => x.Estado, "Cancelado").SetProperty(x => x.FinalizadoEn, now).SetProperty(x => x.ProcesamientoToken, (Guid?)null).SetProperty(x => x.LeaseHasta, (DateTime?)null), ct);
                break;
            case "reintentar":
                if (lot.Estado == "Cancelado") throw PlantillasApiException.Conflict("Un lote cancelado no se reabre.");
                var changed = await db.LoteDetalles.Where(x => x.LoteId == id && x.DocumentoId == null && x.Estado == "Fallido" && x.Reintentable)
                    .ExecuteUpdateAsync(set => set.SetProperty(x => x.Estado, "Pendiente").SetProperty(x => x.Error, (string?)null).SetProperty(x => x.ProximoIntentoEn, (DateTime?)null), ct);
                if (changed == 0) throw PlantillasApiException.Conflict("No hay errores reintentables.");
                lot.Estado = "Procesando"; lot.FinalizadoEn = null; Audit(lot, "LoteReintentado"); break;
            default: throw PlantillasApiException.BadRequest("Acción de lote desconocida.");
        }
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return await GetAsync(id, ct);
    }

    private static string Limit(string s) => s[..Math.Min(2000, s.Length)];
    private void Audit(Lote lot, string action) => db.Bitacoras.Add(new SistemaDocumentos.Api.Models.Firmantes.Bitacora
    { UsuarioId = lot.CreadoPorUsuarioId, Entidad = "Lote", EntidadId = lot.Id.ToString(), Accion = action, CreadoEn = DateTime.UtcNow });
}
