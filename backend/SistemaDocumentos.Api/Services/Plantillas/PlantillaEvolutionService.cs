using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Firmantes;
using SistemaDocumentos.Api.Models.Plantillas;
using SistemaDocumentos.Api.Services.Firmantes;

namespace SistemaDocumentos.Api.Services.Plantillas;

// Reuses the snapshot, resource store, catalog and publication validators. No historical mutation.
public sealed class PlantillaEvolutionService(ApplicationDbContext db, DisenoStorage storage,
    CurrentUserAccessor actor, FirmanteDesignResolver signers, PlantillasService templates,
    SistemaDocumentos.Api.Operations.ResourceStorage resources, IHttpContextAccessor http)
{
    private IQueryable<PlantillaVersion> Versions() => db.PlantillaVersiones.AsNoTracking()
        .Include(x => x.Plantilla).Include(x => x.DisenoRecurso).Include(x => x.Variables)
        .Include(x => x.InstitucionVersion).Include(x => x.TipoDocumento).ThenInclude(x => x.Configuraciones)
        .Include(x => x.Publicacion).AsSplitQuery();

    public async Task<PlantillaVersionDto> CloneAsync(long id, int number, ClonarPlantillaRequest request, CancellationToken ct)
    {
        var name = request.Nombre.Trim();
        if (name.Length is < 1 or > 150) throw PlantillasApiException.BadRequest("Indica un nombre de hasta 150 caracteres.");
        var user = await actor.GetRequiredUserIdAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await PlantillaWriteLock.AcquireAsync(db, id, ct);
        var source = await SourceAsync(id, number, ct);
        CheckResource(source, request.DisenoRecursoEsperadoId);
        using var design = await ReadVerifiedAsync(source.DisenoRecurso, ct);
        await signers.ValidateSnapshotResourcesAsync(design.RootElement, source.InstitucionVersionId, ct);
        var clone = new Plantilla { Nombre = name, Descripcion = source.Plantilla.Descripcion, CreadoPorUsuarioId = user, CreadoEn = DateTime.UtcNow };
        DisenoGuardado? saved = null;
        try
        {
            db.Plantillas.Add(clone); await db.SaveChangesAsync(ct);
            var created = await CopyAsync(source, clone.Id, 1, design.RootElement, $"Clon de plantilla {id}, versión {number}.", user, value => saved = value, ct);
            Audit("PlantillaClonada", clone.Id.ToString(), user, new { PlantillaOrigenId = id, VersionOrigen = number, NuevaVersionId = created.Id });
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        catch { await tx.RollbackAsync(ct); if (saved is not null) await storage.DeleteIfExistsAsync(saved.Uri); throw; }
        return await templates.GetVersionAsync(clone.Id, 1, ct);
    }

    public async Task<PlantillaVersionDto> RestoreAsync(long id, int number, RestaurarVersionRequest request, CancellationToken ct)
    {
        var reason = Reason(request.Motivo); var user = await actor.GetRequiredUserIdAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await PlantillaWriteLock.AcquireAsync(db, id, ct);
        var source = await SourceAsync(id, number, ct);
        CheckResource(source, request.DisenoRecursoEsperadoId);
        var latest = await db.PlantillaVersiones.Where(x => x.PlantillaId == id).MaxAsync(x => x.Numero, ct);
        if (latest != request.UltimaVersionEsperada) throw PlantillasApiException.Conflict("Hay una versión posterior. Actualiza el historial y revisa antes de restaurar.");
        using var design = await ReadVerifiedAsync(source.DisenoRecurso, ct);
        await signers.ValidateSnapshotResourcesAsync(design.RootElement, source.InstitucionVersionId, ct);
        DisenoGuardado? saved = null;
        try
        {
            var created = await CopyAsync(source, id, latest + 1, design.RootElement, $"Restaurada desde v{number}. {reason}", user, value => saved = value, ct);
            Audit("PlantillaVersionRestaurada", id.ToString(), user, new { VersionOrigenId = source.Id, VersionOrigen = number, NuevaVersionId = created.Id, Motivo = reason });
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        catch { await tx.RollbackAsync(ct); if (saved is not null) await storage.DeleteIfExistsAsync(saved.Uri); throw; }
        return await templates.GetVersionAsync(id, latest + 1, ct);
    }

    public async Task<CambioFirmantePreview> PreviewAsync(CambioFirmanteFiltro filter, CancellationToken ct)
    {
        if (filter.FirmanteAnteriorId <= 0 || filter.FirmaNuevaId <= 0 || filter.Nombre?.Length > 150)
            throw PlantillasApiException.BadRequest("Selecciona el firmante anterior y una versión de firma destino.");
        var signature = await db.Firmas.AsNoTracking().Include(x => x.Firmante).ThenInclude(x => x.PersonaVersion)
            .SingleOrDefaultAsync(x => x.Id == filter.FirmaNuevaId, ct) ?? throw PlantillasApiException.NotFound("La firma destino no existe.");
        var institutionVersion = signature.Firmante.InstitucionVersionId;
        await signers.ValidateAsync(JsonSerializer.SerializeToElement(new { canvas = new { objects = new[] {
            new { type = "Group", data = new { kind = "firmante", marcador = "FIRMA_DESTINO", modo = "fijo", firmaId = signature.Id, mostrarNombre = true } }
        } } }), institutionVersion, ct);
        var query = Versions().Where(x => x.Numero == db.PlantillaVersiones.Where(v => v.PlantillaId == x.PlantillaId).Max(v => v.Numero)
            && x.PlantillaId > filter.DespuesDeId && x.InstitucionVersionId == institutionVersion);
        if (filter.InstitucionId is { } institution) query = query.Where(x => x.InstitucionVersion.InstitucionId == institution);
        if (filter.TipoDocumentoId is { } type) query = query.Where(x => x.TipoDocumentoId == type);
        if (!string.IsNullOrWhiteSpace(filter.Nombre)) query = query.Where(x => x.Plantilla.Nombre.Contains(filter.Nombre.Trim()));
        if (filter.PublicacionActiva is { } active) query = query.Where(x => (x.Publicacion != null && x.Publicacion.Activa) == active);
        // Bound work: at most 100 latest snapshots scanned per page, including non-matching drafts.
        var page = await query.OrderBy(x => x.PlantillaId).Take(101).ToListAsync(ct);
        var oldIds = await db.Firmas.Where(x => x.FirmanteId == filter.FirmanteAnteriorId).Select(x => x.Id).ToListAsync(ct);
        var previous = await db.Firmantes.Include(x => x.PersonaVersion).SingleOrDefaultAsync(x => x.Id == filter.FirmanteAnteriorId, ct)
            ?? throw PlantillasApiException.NotFound("El firmante anterior no existe.");
        var results = new List<CambioFirmanteImpacto>();
        foreach (var source in page.Take(100))
        {
            using var snapshot = await ReadVerifiedAsync(source.DisenoRecurso, ct);
            var root = JsonNode.Parse(snapshot.RootElement.GetRawText())!;
            var changed = Replace(root, oldIds, filter.FirmaNuevaId);
            if (changed == 0) continue;
            await signers.ValidateAsync(JsonSerializer.SerializeToElement(root), source.InstitucionVersionId, ct);
            results.Add(new(new(source.PlantillaId, source.Numero, source.DisenoRecursoId), source.Plantilla.Nombre,
                source.InstitucionVersion.Nombre, source.TipoDocumento.Configuraciones.MaxBy(v => v.Numero)!.Nombre,
                FirmantesService.FullName(previous.PersonaVersion), FirmantesService.FullName(signature.Firmante.PersonaVersion), changed));
        }
        return new(results, page.Count > 100 ? page[99].PlantillaId : null);
    }

    public async Task<IReadOnlyList<CambioFirmanteResultado>> ReplaceAsync(CambioFirmanteRequest request, CancellationToken ct)
    {
        var reason = Reason(request.Motivo);
        if (request.OperacionId == Guid.Empty || !request.Confirmado || request.Objetivos is null || request.Objetivos.Count is < 1 or > 100 ||
            request.CantidadConfirmada != request.Objetivos.Count || request.Objetivos.Select(x => x.PlantillaId).Distinct().Count() != request.Objetivos.Count)
            throw PlantillasApiException.BadRequest("Confirma explícitamente entre 1 y 100 plantillas sin duplicados y la cantidad exacta.");
        var user = await actor.GetRequiredUserIdAsync(ct);
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(request))));
        var oldIds = await db.Firmas.AsNoTracking().Where(x => x.FirmanteId == request.FirmanteAnteriorId).Select(x => x.Id).ToListAsync(ct);
        if (oldIds.Count == 0) throw PlantillasApiException.BadRequest("El firmante anterior no tiene firmas.");
        var results = new List<CambioFirmanteResultado>();
        Audit("CambioMasivoFirmanteIniciado", request.OperacionId.ToString("N"), user,
            new { Motivo = reason, Cantidad = request.CantidadConfirmada, request.FirmanteAnteriorId, request.FirmaNuevaId });
        await db.SaveChangesAsync(ct);
        foreach (var target in request.Objetivos.OrderBy(x => x.PlantillaId))
        {
            DisenoGuardado? saved = null;
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            try
            {
                await PlantillaWriteLock.AcquireAsync(db, target.PlantillaId, ct);
                var key = $"{request.OperacionId:N}:{target.PlantillaId}";
                var replay = await db.Bitacoras.AsNoTracking().SingleOrDefaultAsync(x => x.Entidad == "CambioFirmanteOperacion" && x.EntidadId == key, ct);
                if (replay is not null)
                {
                    using var history = JsonDocument.Parse(replay.DatosNuevos!);
                    if (replay.UsuarioId != user || history.RootElement.GetProperty("Huella").GetString() != fingerprint)
                        throw PlantillasApiException.Conflict("El identificador de operación ya se usó con otros parámetros o usuario.");
                    results.Add(new(target.PlantillaId, "Existente", history.RootElement.GetProperty("Numero").GetInt32(), 200, "Se recuperó el resultado previo; no se creó otra versión."));
                    await tx.CommitAsync(ct); continue;
                }
                var latest = await db.PlantillaVersiones.Where(x => x.PlantillaId == target.PlantillaId).MaxAsync(x => x.Numero, ct);
                if (latest != target.VersionEsperada) throw PlantillasApiException.Conflict("Otra operación creó una versión. Recalcula el impacto.");
                var source = await SourceAsync(target.PlantillaId, latest, ct);
                CheckResource(source, target.DisenoRecursoEsperadoId);
                using var snapshot = await ReadVerifiedAsync(source.DisenoRecurso, ct);
                var root = JsonNode.Parse(snapshot.RootElement.GetRawText())!;
                var count = Replace(root, oldIds, request.FirmaNuevaId);
                if (count == 0)
                {
                    results.Add(new(target.PlantillaId, "Omitida", null, 200, "La configuración ya no contiene el firmante anterior."));
                    await tx.CommitAsync(ct); continue;
                }
                var design = JsonSerializer.SerializeToElement(root);
                // Locks the operative target signer for the complete version transaction, excluding concurrent deactivation.
                var signerId = await db.Firmas.Where(x => x.Id == request.FirmaNuevaId).Select(x => (long?)x.FirmanteId).SingleOrDefaultAsync(ct)
                    ?? throw PlantillasApiException.NotFound("La firma destino no existe.");
                await db.Firmantes.FromSqlInterpolated(db.SelectSql($"SELECT * FROM `Firmante` WHERE `Id` = {signerId} FOR SHARE")).AsNoTracking().ToListAsync(ct);
                await signers.ValidateAsync(design, source.InstitucionVersionId, ct);
                var created = await CopyAsync(source, source.PlantillaId, latest + 1, design, $"Cambio masivo de firmante. {reason}", user, value => saved = value, ct);
                Audit("CambioMasivoFirmante", key, user, new { Huella = fingerprint, Numero = created.Numero, VersionOrigenId = source.Id,
                    NuevaVersionId = created.Id, request.FirmanteAnteriorId, request.FirmaNuevaId, Marcadores = count, Motivo = reason, Cantidad = request.CantidadConfirmada }, "CambioFirmanteOperacion");
                await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
                results.Add(new(target.PlantillaId, "Actualizada", created.Numero, 201, "Nueva versión en borrador; publicación explícita pendiente."));
            }
            catch (PlantillasApiException e)
            {
                await tx.RollbackAsync(ct); if (saved is not null) await storage.DeleteIfExistsAsync(saved.Uri);
                results.Add(new(target.PlantillaId, "Error", null, e.StatusCode, e.Message));
            }
            catch
            {
                await tx.RollbackAsync(ct); if (saved is not null) await storage.DeleteIfExistsAsync(saved.Uri);
                throw; // Transient/unexpected failures are surfaced; replay recovers already committed items.
            }
            finally { db.ChangeTracker.Clear(); }
        }
        Audit("CambioMasivoFirmanteResultados", request.OperacionId.ToString("N"), user,
            new { Motivo = reason, Cantidad = results.Count, Actualizadas = results.Count(x => x.Estado == "Actualizada"), Errores = results.Count(x => x.Estado == "Error") });
        await db.SaveChangesAsync(ct);
        return results;
    }

    private async Task<PlantillaVersion> SourceAsync(long id, int number, CancellationToken ct) =>
        await Versions().SingleOrDefaultAsync(x => x.PlantillaId == id && x.Numero == number, ct)
        ?? throw PlantillasApiException.NotFound("La versión origen no existe.");

    private async Task<JsonDocument> ReadVerifiedAsync(Recurso resource, CancellationToken ct)
    {
        var path = resources.Resolve(resource.Uri);
        if (!File.Exists(path)) throw PlantillasApiException.Conflict("Falta el diseño histórico. No se creará una copia incompleta.");
        if (new FileInfo(path).Length != resource.Bytes) throw PlantillasApiException.Conflict("El diseño histórico no supera la verificación de integridad.");
        var bytes = await File.ReadAllBytesAsync(path, ct);
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(resource.Sha256, StringComparison.OrdinalIgnoreCase))
            throw PlantillasApiException.Conflict("El diseño histórico no supera la verificación de integridad.");
        try { return JsonDocument.Parse(bytes); }
        catch (JsonException) { throw PlantillasApiException.Conflict("El diseño histórico no contiene un JSON válido."); }
    }

    private async Task<PlantillaVersion> CopyAsync(PlantillaVersion source, long id, int number, JsonElement design,
        string notes, string user, Action<DisenoGuardado> register, CancellationToken ct)
    {
        var saved = await storage.SaveAsync(id, number, design, ct); register(saved);
        // Separate mutable draft JSON resource; embedded images and canonical private signature references are preserved.
        var resource = new Recurso { NombreOriginal = saved.NombreOriginal, Uri = saved.Uri, Mime = "application/json", Bytes = saved.Bytes, Sha256 = saved.Sha256, CreadoEn = DateTime.UtcNow };
        var version = new PlantillaVersion { PlantillaId = id, Numero = number, TipoDocumentoId = source.TipoDocumentoId,
            InstitucionVersionId = source.InstitucionVersionId, DisenoRecurso = resource, AnchoPt = source.AnchoPt, AltoPt = source.AltoPt,
            CreadoPorUsuarioId = user, CreadoEn = DateTime.UtcNow, NotasCambio = notes,
            Variables = source.Variables.Select(v => new PlantillaVariable { VariableId = v.VariableId, Obligatoria = v.Obligatoria, ValorPredeterminado = v.ValorPredeterminado }).ToList() };
        db.PlantillaVersiones.Add(version); await db.SaveChangesAsync(ct);
        return version;
    }
    private static void CheckResource(PlantillaVersion source, long expected)
    {
        if (source.DisenoRecursoId != expected) throw PlantillasApiException.Conflict("El diseño origen cambió. Vuelve a abrir la versión antes de continuar.");
    }
    private static string Reason(string value)
    {
        var reason = value?.Trim() ?? "";
        if (reason.Length is < 3 or > 1000) throw PlantillasApiException.BadRequest("Indica un motivo de 3 a 1000 caracteres.");
        return reason;
    }
    private static int Replace(JsonNode root, IReadOnlyCollection<long> oldIds, long newId)
    {
        var count = 0;
        foreach (var marker in Markers(root["canvas"]?["objects"]))
        {
            var data = marker["data"]!;
            if (data["modo"]?.GetValue<string>() != "fijo" || !oldIds.Contains(data["firmaId"]?.GetValue<long>() ?? 0)) continue;
            if (data["firmaId"]!.GetValue<long>() == newId) continue;
            data["firmaId"] = newId;
            // Rendered private pixels/name are resolved by the canonical resolver, not copied from the previous person.
            // Visible generic placeholder in either editor, no old private name/image carried forward.
            var width = marker["width"]?.GetValue<double>() ?? 300;
            var height = marker["height"]?.GetValue<double>() ?? 170;
            marker["objects"] = new JsonArray(
                JsonSerializer.SerializeToNode(new { type = "Rect", left = 0, top = 0, originX = "center", originY = "center", width, height, fill = "#f8fafc", strokeWidth = 0 }),
                JsonSerializer.SerializeToNode(new { type = "Textbox", left = 0, top = 0, originX = "center", originY = "center", width = width - 12,
                    text = "FIRMANTE INSTITUCIONAL\nNueva firma configurada\nSe resuelve al emitir", fontSize = 13, fontFamily = "Arial", fill = "#1e3a5f", textAlign = "center" }));
            count++;
        }
        return count;
    }
    private static IEnumerable<JsonObject> Markers(JsonNode? node)
    {
        if (node is not JsonArray items) yield break;
        foreach (var item in items.OfType<JsonObject>())
        {
            if (item["data"]?["kind"]?.GetValue<string>() == "firmante") { yield return item; continue; }
            foreach (var child in Markers(item["objects"])) yield return child;
        }
    }
    private void Audit(string action, string id, string user, object detail, string entity = "Plantilla") => db.Bitacoras.Add(new Bitacora {
        UsuarioId = user, Accion = action, Entidad = entity, EntidadId = id, CreadoEn = DateTime.UtcNow,
        UsuarioIdentificador = http.HttpContext?.User.Identity?.Name,
        DatosNuevos = JsonSerializer.Serialize(detail), Detalle = "Operación de configuración futura; no modifica documentos emitidos." });
}
