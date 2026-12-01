using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Firmantes;
using SistemaDocumentos.Api.Models.Plantillas;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Firmantes;

public sealed class FirmantesService(ApplicationDbContext db, CurrentUserAccessor currentUser,
    FirmaStorage storage, IHttpContextAccessor http)
{
    private IQueryable<Firmante> Query() => db.Firmantes.AsNoTracking().Include(x => x.PersonaVersion)
        .Include(x => x.InstitucionVersion).Include(x => x.Firmas);
    public async Task<IReadOnlyList<FirmanteDto>> ListAsync(CancellationToken ct) =>
        (await Query().OrderByDescending(x => x.Id).ToListAsync(ct)).Select(Map).ToArray();
    public async Task<FirmanteDto> GetAsync(long id, CancellationToken ct) => Map(await FindAsync(id, ct));
    private async Task<Firmante> FindAsync(long id, CancellationToken ct) => await Query().SingleOrDefaultAsync(x => x.Id == id, ct)
        ?? throw PlantillasApiException.NotFound("El firmante no existe.");
    public async Task<IReadOnlyList<FirmanteDto>> HistoryAsync(long id, CancellationToken ct)
    {
        var source = await FindAsync(id, ct);
        return (await Query().Where(x => x.PersonaVersion.PersonaId == source.PersonaVersion.PersonaId).OrderBy(x => x.Id).ToListAsync(ct)).Select(Map).ToArray();
    }
    public async Task<IReadOnlyList<FirmanteOpcionDto>> OptionsAsync(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var signers = await Query().Where(x => x.Activo && x.InstitucionVersion.Institucion.Activa && x.Inicio <= today && (x.Fin == null || x.Fin >= today)).ToListAsync(ct);
        return signers.SelectMany(x => x.Firmas.OrderByDescending(f => f.Numero).Select(f => new FirmanteOpcionDto(
            x.Id, f.Id, f.Numero, FullName(x.PersonaVersion), x.Cargo, x.InstitucionVersion.Nombre, x.InstitucionVersionId))).ToArray();
    }

    public async Task<FirmanteDto> CreateAsync(FirmanteCrearRequest request, long? previousId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Nombre) || string.IsNullOrWhiteSpace(request.Cargo)) throw PlantillasApiException.BadRequest("Nombre y cargo son obligatorios.");
        if (request.Inicio == default || request.Fin < request.Inicio) throw PlantillasApiException.BadRequest("Revisa la vigencia del nombramiento.");
        if (!await db.InstitucionVersiones.AnyAsync(x => x.Id == request.InstitucionVersionId, ct)) throw PlantillasApiException.BadRequest("La institución no existe.");
        if (!await db.InstitucionVersiones.AnyAsync(x => x.Id == request.InstitucionVersionId && x.Institucion.Activa, ct)) throw PlantillasApiException.Conflict("La institución está inactiva.");
        var user = await currentUser.GetRequiredUserIdAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        Persona person;
        if (previousId.HasValue)
        {
            var previous = await FindAsync(previousId.Value, ct);
            person = (await db.Personas.FromSqlInterpolated(db.SelectSql($"SELECT * FROM `Persona` WHERE `Id` = {previous.PersonaVersion.PersonaId} FOR UPDATE")).ToListAsync(ct)).Single();
        }
        else { person = new Persona { CreadoEn = DateTime.UtcNow }; db.Personas.Add(person); await db.SaveChangesAsync(ct); }
        // Lectura actual bloqueante para no reutilizar un número tras esperar otra edición.
        var versions = await db.PersonaVersiones.FromSqlInterpolated(db.SelectSql($"SELECT * FROM `PersonaVersion` WHERE `PersonaId` = {person.Id} FOR UPDATE")).ToListAsync(ct);
        var version = new PersonaVersion { PersonaId = person.Id, Numero = versions.Select(x => x.Numero).DefaultIfEmpty().Max() + 1,
            Nombre = request.Nombre.Trim(), ApellidoPaterno = Clean(request.ApellidoPaterno), ApellidoMaterno = Clean(request.ApellidoMaterno),
            Tratamiento = Clean(request.Tratamiento), CreadoEn = DateTime.UtcNow };
        var signer = new Firmante { PersonaVersion = version, InstitucionVersionId = request.InstitucionVersionId,
            Cargo = request.Cargo.Trim(), Inicio = request.Inicio, Fin = request.Fin, CreadoEn = DateTime.UtcNow };
        db.Firmantes.Add(signer); await db.SaveChangesAsync(ct);
        Audit(user, previousId.HasValue ? "FirmanteNuevaVersion" : "FirmanteCreado", signer.Id, new { AnteriorId = previousId, version.Numero });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return await GetAsync(signer.Id, ct);
    }

    public async Task<FirmaDto> UploadAsync(long id, IFormFile file, IFormFile? seal, CancellationToken ct)
    {
        await FindAsync(id, ct);
        var user = await currentUser.GetRequiredUserIdAsync(ct);
        Recurso? image = null, sealImage = null;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var signer = await LockAsync(id, ct);
            if (!signer.Activo) throw PlantillasApiException.Conflict("Activa el firmante antes de agregar una firma.");
            image = await storage.SaveAsync(file, ct);
            if (seal is not null) sealImage = await storage.SaveAsync(seal, ct);
            var previous = await db.Firmas.FromSqlInterpolated(db.SelectSql($"SELECT * FROM `Firma` WHERE `FirmanteId` = {id} FOR UPDATE")).ToListAsync(ct);
            var signature = new Firma { FirmanteId = id, Numero = previous.Select(x => x.Numero).DefaultIfEmpty().Max() + 1,
                Recurso = image, SelloRecurso = sealImage, CreadoEn = DateTime.UtcNow };
            db.Firmas.Add(signature); await db.SaveChangesAsync(ct);
            Audit(user, "FirmaAgregada", id, new { FirmaId = signature.Id, signature.Numero, TieneSello = sealImage is not null });
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            return new(signature.Id, signature.Numero, signature.CreadoEn, signature.SelloRecursoId.HasValue);
        }
        catch { await tx.RollbackAsync(CancellationToken.None); if (image is not null) storage.Cleanup(image); if (sealImage is not null) storage.Cleanup(sealImage); throw; }
    }

    public async Task<FirmanteDto> SetActiveAsync(long id, bool active, CancellationToken ct)
    {
        var user = await currentUser.GetRequiredUserIdAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var signer = await LockAsync(id, ct); var before = signer.Activo; signer.Activo = active;
        Audit(user, active ? "FirmanteActivado" : "FirmanteDesactivado", id, new { Activo = active }, new { Activo = before });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return await GetAsync(id, ct);
    }

    public async Task ReplaceAsync(long id, ReemplazarFirmanteRequest request, CancellationToken ct)
    {
        if (id == request.NuevoFirmanteId || request.Fecha < DateOnly.FromDateTime(DateTime.UtcNow))
            throw PlantillasApiException.BadRequest("Selecciona otro firmante y una fecha de hoy o futura.");
        var user = await currentUser.GetRequiredUserIdAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Orden estable para evitar interbloqueos al reemplazar dos nombramientos simultáneamente.
        var first = await LockAsync(Math.Min(id, request.NuevoFirmanteId), ct);
        var second = await LockAsync(Math.Max(id, request.NuevoFirmanteId), ct);
        var old = first.Id == id ? first : second; var next = first.Id == id ? second : first;
        if (old.Fin.HasValue && old.Fin.Value < request.Fecha.AddDays(-1))
            throw PlantillasApiException.Conflict("El nombramiento anterior ya terminó; un reemplazo no puede extender su vigencia.");
        if (!old.Activo || !next.Activo || request.Fecha <= old.Inicio || next.Inicio != request.Fecha || next.Fin < request.Fecha ||
            !string.Equals(old.Cargo, next.Cargo, StringComparison.OrdinalIgnoreCase))
            throw PlantillasApiException.BadRequest("Ambos deben estar activos y compartir cargo; el nuevo debe iniciar en la fecha de reemplazo, posterior al inicio anterior.");
        var oldInstitution = await db.InstitucionVersiones.Where(x => x.Id == old.InstitucionVersionId).Select(x => x.InstitucionId).SingleAsync(ct);
        var newInstitution = await db.InstitucionVersiones.Where(x => x.Id == next.InstitucionVersionId).Select(x => x.InstitucionId).SingleAsync(ct);
        if (oldInstitution != newInstitution || !await db.Firmas.AnyAsync(x => x.FirmanteId == next.Id, ct))
            throw PlantillasApiException.BadRequest("El nuevo firmante necesita firma e institución compatible.");
        var latestSignature = await db.Firmas.AsNoTracking().Where(x => x.FirmanteId == next.Id)
            .OrderByDescending(x => x.Numero).Select(x => x.Id).FirstAsync(ct);
        await ReadImageAsync(latestSignature, false, ct);
        old.Fin = request.Fecha.AddDays(-1);
        Audit(user, "FirmanteReemplazado", id, new { NuevoFirmanteId = next.Id, request.Fecha }, new { FirmanteAnteriorId = old.Id });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    private async Task<Firmante> LockAsync(long id, CancellationToken ct) =>
        (await db.Firmantes.FromSqlInterpolated(db.SelectSql($"SELECT * FROM `Firmante` WHERE `Id` = {id} FOR UPDATE")).ToListAsync(ct)).SingleOrDefault()
        ?? throw PlantillasApiException.NotFound("El firmante no existe.");

    public async Task<FirmaImagen> ReadImageAsync(long firmaId, bool seal, CancellationToken ct)
    {
        var signature = await db.Firmas.AsNoTracking().Include(x => x.Recurso).Include(x => x.SelloRecurso).SingleOrDefaultAsync(x => x.Id == firmaId, ct)
            ?? throw PlantillasApiException.NotFound("La versión de firma no existe.");
        var resource = seal ? signature.SelloRecurso ?? throw PlantillasApiException.NotFound("Esta versión no tiene sello.") : signature.Recurso;
        return await storage.ReadAsync(resource, ct);
    }
    public async Task<IReadOnlyList<DocumentoFirmaDto>> DocumentSignaturesAsync(long id, CancellationToken ct)
    {
        if (!await db.Documentos.AnyAsync(x=>x.Id==id,ct)) throw PlantillasApiException.NotFound("El documento no existe.");
        return (await db.DocumentoFirmas.AsNoTracking().Include(x => x.Firma).ThenInclude(x => x.Firmante).ThenInclude(x => x.PersonaVersion)
            .Include(x => x.Firma).ThenInclude(x => x.Firmante).ThenInclude(x => x.InstitucionVersion).Where(x => x.DocumentoId == id).OrderBy(x => x.Orden).ToListAsync(ct))
        .Select(x => new DocumentoFirmaDto(x.Marcador, x.Orden, FullName(x.Firma.Firmante.PersonaVersion), x.Firma.Firmante.Cargo,
            x.Firma.Firmante.InstitucionVersion.Nombre, x.Firma.Firmante.PersonaVersion.Numero, x.Firma.Numero, x.AplicadoEn)).ToArray();
    }

    private void Audit(string user, string action, long id, object data, object? before = null) => db.Bitacoras.Add(new Bitacora {
        UsuarioId = user, Accion = action, Entidad = "Firmante", EntidadId = id.ToString(), CreadoEn = DateTime.UtcNow,
        IP = http.HttpContext?.Connection.RemoteIpAddress?.ToString(), DatosNuevos = JsonSerializer.Serialize(data),
        DatosAnteriores = before is null ? null : JsonSerializer.Serialize(before) });
    public static string FullName(PersonaVersion p) => string.Join(" ", new[] {p.Tratamiento,p.Nombre,p.ApellidoPaterno,p.ApellidoMaterno}.Where(x => !string.IsNullOrWhiteSpace(x)));
    private static string? Clean(string? x) => string.IsNullOrWhiteSpace(x) ? null : x.Trim();
    private static FirmanteDto Map(Firmante x) { var today = DateOnly.FromDateTime(DateTime.UtcNow); return new(x.Id, x.PersonaVersion.PersonaId,
        x.PersonaVersion.Numero, x.PersonaVersion.Nombre, x.PersonaVersion.ApellidoPaterno, x.PersonaVersion.ApellidoMaterno, x.PersonaVersion.Tratamiento,
        FullName(x.PersonaVersion), x.InstitucionVersionId, x.InstitucionVersion.Nombre, x.Cargo, x.Inicio, x.Fin, x.Activo,
        x.Activo && x.Inicio <= today && (x.Fin is null || x.Fin >= today), x.Firmas.OrderByDescending(f => f.Numero).Select(f => new FirmaDto(f.Id, f.Numero, f.CreadoEn, f.SelloRecursoId.HasValue)).ToArray()); }
}
