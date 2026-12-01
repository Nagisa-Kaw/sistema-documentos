using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Firmantes;
using SistemaDocumentos.Api.Models.Plantillas;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Firmantes;

public sealed record FirmaPreparada(string Marcador, long FirmaId, int Orden);
public sealed record FirmantesResueltos(JsonElement Diseno, IReadOnlyList<FirmaPreparada> Firmas);

public sealed class FirmanteDesignResolver(ApplicationDbContext db, FirmaStorage storage, InstitucionLogoStorage logos)
{
    private IQueryable<Firma> Signatures() => db.Firmas.AsNoTracking().Include(x => x.Recurso).Include(x => x.SelloRecurso)
        .Include(x => x.Firmante).ThenInclude(x => x.PersonaVersion)
        .Include(x => x.Firmante).ThenInclude(x => x.InstitucionVersion);

    // Draft restoration may reference an inactive historical signer; it never reactivates it.
    // Publishing and issuing still call ValidateAsync, which enforces current availability.
    public async Task ValidateSnapshotResourcesAsync(JsonElement design, long institutionId, CancellationToken ct)
    {
        var root = JsonNode.Parse(design.GetRawText())!;
        foreach (var marker in Markers(root["canvas"]?["objects"]))
        {
            if (marker["data"]?["modo"] is not JsonValue mode || !mode.TryGetValue<string>(out var value) || value != "fijo" ||
                marker["data"]?["firmaId"] is not JsonValue idValue || !idValue.TryGetValue<long>(out var id) || id <= 0)
                throw PlantillasApiException.Conflict("El snapshot histórico necesita una referencia de firma fija válida antes de copiarse.");
            var signature = await Signatures().SingleOrDefaultAsync(x => x.Id == id, ct)
                ?? throw PlantillasApiException.Conflict("Falta un recurso histórico de firma. No se creó el borrador.");
            await storage.ReadAsync(signature.Recurso, ct);
            if (signature.SelloRecurso is not null) await storage.ReadAsync(signature.SelloRecurso, ct);
        }
        if (OficioDesignValidation.IsOficio(design) && root["oficio"]?["showLogo"]?.GetValue<bool>() == true)
        {
            var institution = await db.InstitucionVersiones.AsNoTracking().Include(x => x.LogoRecurso).SingleAsync(x => x.Id == institutionId, ct);
            if (institution.LogoRecurso is null) throw PlantillasApiException.Conflict("Falta el logo histórico de la institución.");
            await logos.ReadAsync(institution.LogoRecurso, ct);
        }
    }

    public async Task<IReadOnlyList<FirmaPreparada>> ValidateAsync(JsonElement design, long institutionId, CancellationToken ct)
    {
        var root = JsonNode.Parse(design.GetRawText())!;
        var markers = Markers(root["canvas"]?["objects"]).ToArray();
        if (markers.Length > 12) throw PlantillasApiException.BadRequest("Se admiten hasta 12 espacios de firmante por documento.");
        var result = new List<FirmaPreparada>();
        foreach (var marker in markers)
        {
            var data = marker["data"]!;
            var key = Text(data["marcador"]);
            if (!Regex.IsMatch(key, "^[A-Z][A-Z0-9_]{0,79}$") || result.Any(x => x.Marcador == key))
                throw PlantillasApiException.BadRequest("Cada espacio de firma necesita un identificador único, por ejemplo FIRMA_DIRECTOR.");
            if (Text(data["modo"]) != "fijo" || data["firmaId"] is not JsonValue idValue || !idValue.TryGetValue<long>(out var id) || id <= 0)
                throw PlantillasApiException.BadRequest($"Configura una versión de firma fija para {key}. La selección dinámica por cargo todavía no está habilitada.");
            if (!string.Equals(Text(marker["type"]), "Group", StringComparison.OrdinalIgnoreCase))
                throw PlantillasApiException.BadRequest("El espacio de firmante debe conservar su grupo institucional.");
            var signature = await Signatures().SingleOrDefaultAsync(x => x.Id == id, ct)
                ?? throw PlantillasApiException.BadRequest($"La firma configurada en {key} no existe.");
            EnsureAvailable(signature, institutionId);
            await storage.ReadAsync(signature.Recurso, ct);
            if (signature.SelloRecurso is not null) await storage.ReadAsync(signature.SelloRecurso, ct);
            if (!Flag(data, "mostrarFirma", true) && !Flag(data, "mostrarNombre", true) && !Flag(data, "mostrarCargo", true) && !Flag(data, "mostrarInstitucion", false) && !Flag(data, "mostrarSello", false))
                throw PlantillasApiException.BadRequest($"Activa al menos un componente visual en {key}.");
            if (Flag(data, "mostrarSello", false) && signature.SelloRecurso is null)
                throw PlantillasApiException.BadRequest($"La versión seleccionada en {key} no tiene sello.");
            result.Add(new(key, id, result.Count + 1));
        }
        return result;
    }

    public async Task<FirmantesResueltos> ResolveAsync(JsonElement design, long versionId, long institutionId, CancellationToken ct)
    {
        var bindings = await ValidateAsync(design, institutionId, ct);
        var stored = await db.PlantillaFirmantes.AsNoTracking().Where(x => x.PlantillaVersionId == versionId).OrderBy(x => x.Orden).ToListAsync(ct);
        if (!bindings.SequenceEqual(stored.Select(x => new FirmaPreparada(x.Marcador, x.FirmaId, x.Orden))))
            throw PlantillasApiException.Conflict("Los espacios de firma no coinciden con la publicación. Crea y publica una nueva versión.");
        return new(await ResolveContentAsync(design, institutionId, ct), bindings);
    }

    public async Task<JsonElement> PreviewAsync(JsonElement design, long institutionId, CancellationToken ct)
    {
        await ValidateAsync(design, institutionId, ct);
        return await ResolveContentAsync(design, institutionId, ct);
    }

    private async Task<JsonElement> ResolveContentAsync(JsonElement design, long institutionId, CancellationToken ct)
    {
        var root = JsonNode.Parse(design.GetRawText())!;
        foreach (var marker in Markers(root["canvas"]?["objects"]))
        {
            var data = marker["data"]!;
            var signature = await Signatures().SingleAsync(x => x.Id == data["firmaId"]!.GetValue<long>(), ct);
            marker["objects"] = await ContentAsync(marker, signature, ct);
        }
        if (OficioDesignValidation.IsOficio(design) && root["canvas"]?["objects"] is JsonArray objects)
        {
            // Reference is the published institution version; never a logo supplied by the client.
            foreach (var previous in objects.OfType<JsonObject>().Where(o => Text(o["data"]?["kind"]) == "institutionLogo").ToArray()) objects.Remove(previous);
            if (root["oficio"]?["showLogo"]?.GetValue<bool>() == true)
            {
                var institution = await db.InstitucionVersiones.AsNoTracking().Include(x => x.LogoRecurso).SingleAsync(x => x.Id == institutionId, ct);
                if (institution.LogoRecurso is null) throw PlantillasApiException.Conflict("La versión institucional no tiene logo. Configúralo o desactiva el membrete con logo.");
                objects.Add(JsonSerializer.SerializeToNode(new { type = "Image", data = new { kind = "institutionLogo" },
                    src = "data:image/png;base64," + Convert.ToBase64String(await logos.ReadAsync(institution.LogoRecurso, ct)), width = 80, height = 80 }));
            }
        }
        return JsonSerializer.SerializeToElement(root);
    }

    // Se llama dentro de la misma transacción de emisión. Bloquea el estado operativo.
    public async Task RecheckAsync(long versionId, long institutionId, IReadOnlyList<FirmaPreparada> prepared, CancellationToken ct)
    {
        var stored = await db.PlantillaFirmantes.AsNoTracking().Where(x => x.PlantillaVersionId == versionId).OrderBy(x => x.Orden).ToListAsync(ct);
        if (!prepared.SequenceEqual(stored.Select(x => new FirmaPreparada(x.Marcador, x.FirmaId, x.Orden))))
            throw PlantillasApiException.Conflict("La preparación no coincide con las firmas publicadas.");
        var signatures = await Signatures().Where(x => prepared.Select(p => p.FirmaId).Contains(x.Id)).ToListAsync(ct);
        foreach (var id in signatures.Select(x => x.FirmanteId).Distinct().Order())
        {
            // Lectura compartida: varias emisiones pueden usar un firmante, pero
            // su desactivación/cambio sigue esperando el fin de las transacciones.
            var locked = (await db.Firmantes.FromSqlInterpolated(db.SelectSql($"SELECT * FROM `Firmante` WHERE `Id` = {id} FOR SHARE")).AsNoTracking().ToListAsync(ct)).Single();
            foreach (var signature in signatures.Where(x => x.FirmanteId == id))
            {
                signature.Firmante.Activo = locked.Activo; signature.Firmante.Inicio = locked.Inicio; signature.Firmante.Fin = locked.Fin;
                EnsureAvailable(signature, institutionId); await storage.ReadAsync(signature.Recurso, ct);
                if (signature.SelloRecurso is not null) await storage.ReadAsync(signature.SelloRecurso, ct);
            }
        }
        if (signatures.Count != prepared.Select(x => x.FirmaId).Distinct().Count()) throw PlantillasApiException.Conflict("Falta una versión de firma.");
    }

    private static void EnsureAvailable(Firma signature, long institutionId)
    {
        var signer = signature.Firmante; var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (!signer.Activo) throw PlantillasApiException.Conflict("El firmante configurado está inactivo.");
        if (signer.Inicio > today || signer.Fin < today) throw PlantillasApiException.Conflict("El firmante está fuera de vigencia.");
        if (signer.InstitucionVersionId != institutionId) throw PlantillasApiException.BadRequest("La versión institucional del firmante debe coincidir con la plantilla.");
    }
    private static IEnumerable<JsonObject> Markers(JsonNode? node)
    {
        if (node is not JsonArray array) yield break;
        foreach (var item in array.OfType<JsonObject>())
        {
            if (item["data"] is JsonObject data && Text(data["kind"]) == "firmante") { yield return item; continue; }
            foreach (var child in Markers(item["objects"])) yield return child;
        }
    }
    private async Task<JsonArray> ContentAsync(JsonObject marker, Firma signature, CancellationToken ct)
    {
        var data = marker["data"]!;
        var width = Math.Clamp(Number(marker["width"], 300), 80, 1000);
        var height = Math.Clamp(Number(marker["height"], 170), 80, 1000);
        var fontSize = Math.Clamp(Number(data["firmanteFontSize"], 13), 6, 40);
        var color = Text(data["firmanteColor"]); if (!Regex.IsMatch(color, "^#[0-9a-fA-F]{6}$")) color = "#1f2937";
        var lines = new List<string>();
        if (Flag(data, "mostrarNombre", true)) lines.Add(FirmantesService.FullName(signature.Firmante.PersonaVersion));
        if (Flag(data, "mostrarCargo", true)) lines.Add(signature.Firmante.Cargo);
        if (Flag(data, "mostrarInstitucion", false)) lines.Add(signature.Firmante.InstitucionVersion.Nombre);
        // Ajuste conservador para textos largos: no recorta ni pisa el área de firma.
        var longest = lines.Select(x => x.Length).DefaultIfEmpty(1).Max();
        fontSize = Math.Min(fontSize, (width - 8) / (longest * .65));
        if (fontSize < 5) throw PlantillasApiException.BadRequest("Amplía el espacio de firmante para que el texto sea legible.");
        var lineHeight = fontSize * 1.4;
        var imageHeight = height - lines.Count * lineHeight - 8;
        if (imageHeight < 12) throw PlantillasApiException.BadRequest("El espacio de firmante es demasiado pequeño.");
        var children = new JsonArray(JsonSerializer.SerializeToNode(new { type = "Rect", left = 0, top = 0, originX = "center", originY = "center", width, height, fill = "transparent", strokeWidth = 0 }));
        async Task AddImage(Recurso resource, double centerX, double availableWidth)
        {
            var image = await storage.ReadAsync(resource, ct);
            var scale = Math.Min(availableWidth / image.Width, imageHeight / image.Height);
            children.Add(JsonSerializer.SerializeToNode(new { type = "Image", left = centerX, top = -height / 2 + imageHeight / 2,
                originX = "center", originY = "center", width = image.Width, height = image.Height, scaleX = scale, scaleY = scale, src = image.DataUrl }));
        }
        var showSeal = Flag(data, "mostrarSello", false) && signature.SelloRecurso is not null;
        if (Flag(data, "mostrarFirma", true)) await AddImage(signature.Recurso, showSeal ? -width * .18 : 0, width * (showSeal ? .60 : .92));
        if (showSeal) await AddImage(signature.SelloRecurso!, width * .32, width * .30);
        for (var i = 0; i < lines.Count; i++) children.Add(JsonSerializer.SerializeToNode(new {
            type = "Text", text = lines[i], left = 0, top = -height / 2 + imageHeight + 4 + i * lineHeight,
            originX = "center", originY = "top", fontSize, fontFamily = "Arial", fill = color, textAlign = "center" }));
        return children;
    }
    private static string Text(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
    private static double Number(JsonNode? node, double fallback) => node is JsonValue v && v.TryGetValue<double>(out var d) && double.IsFinite(d) ? d : fallback;
    private static bool Flag(JsonNode node, string key, bool fallback) => node[key] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : fallback;
}
