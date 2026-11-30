using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Plantillas;
using SistemaDocumentos.Api.Models.Firmantes;
using SistemaDocumentos.Api.Services.Documentos;

namespace SistemaDocumentos.Api.Services.Plantillas;

public sealed class CatalogosService(ApplicationDbContext db, CurrentUserAccessor users, InstitucionLogoStorage logos)
{
    public async Task<VariableDto> CreateVariableAsync(CrearVariableCatalogoRequest request, CancellationToken ct)
    {
        // Validar también fuera de MVC. No se admite ConfiguracionJson arbitrario ni editar claves existentes.
        if (!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(request,
            new System.ComponentModel.DataAnnotations.ValidationContext(request), [], true))
            throw PlantillasApiException.BadRequest("La clave o el tipo de variable no son válidos.");
        if (new[] { "FOLIO", "NUMERO_DOCUMENTO", "QR", "INSTITUCION", "SIGLAS_INSTITUCION", "TIPO_DOCUMENTO" }.Contains(request.Clave))
            throw PlantillasApiException.BadRequest("La clave está reservada para un valor controlado por el servidor.");
        var id = await WriteAsync(async () =>
        {
            if (await db.Variables.AnyAsync(x => x.Clave == request.Clave, ct))
                throw PlantillasApiException.Conflict("La clave ya existe; no se modificó su tipo ni sus asociaciones.");
            var variable = new Variable { Clave = request.Clave, Tipo = Enum.Parse<TipoVariable>(request.Tipo, true),
                Descripcion = Clean(request.Descripcion) };
            db.Variables.Add(variable); await db.SaveChangesAsync(ct);
            await AuditAsync("Variable", variable.Id, "VariableCreada", new { variable.Clave, Tipo = request.Tipo }, ct);
            return variable.Id;
        }, ct);
        return new VariableDto(id, request.Clave, request.Tipo, Clean(request.Descripcion), null);
    }

    private IQueryable<Institucion> Institutions => db.Instituciones.AsNoTracking().Include(x => x.Versiones);
    private IQueryable<TipoDocumento> Types => db.TiposDocumento.AsNoTracking().Include(x => x.Configuraciones);
    public async Task<IReadOnlyList<InstitucionAdministrativaDto>> InstitutionsAsync(CancellationToken ct) =>
        (await Institutions.OrderBy(x => x.Id).ToListAsync(ct)).Select(Map).ToArray();
    public async Task<InstitucionAdministrativaDto> InstitutionAsync(long id, CancellationToken ct) =>
        Map(await Institutions.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw PlantillasApiException.NotFound("La institución no existe."));
    public async Task<IReadOnlyList<TipoAdministrativoDto>> TypesAsync(CancellationToken ct) =>
        (await Types.OrderBy(x => x.Id).ToListAsync(ct)).Select(Map).ToArray();
    public async Task<TipoAdministrativoDto> TypeAsync(long id, CancellationToken ct) =>
        Map(await Types.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw PlantillasApiException.NotFound("El tipo documental no existe."));

    // Bloqueo entre instancias de API: protege numeración de versiones y reserva de prefijos
    // históricos entre instituciones. No interviene en los contadores de emisión.
    private async Task<long> WriteAsync(Func<Task<long>> change, CancellationToken ct, Action? beforeCommit = null)
    {
        await db.Database.OpenConnectionAsync(ct);
        var connection = db.Database.GetDbConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT GET_LOCK('SistemaDocumentos.catalogos', 10)";
        var taken = false;
        try
        {
            taken = Convert.ToInt32(await command.ExecuteScalarAsync(ct)) == 1;
            if (!taken) throw PlantillasApiException.Conflict("El catálogo está ocupado; vuelve a intentar.");
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var result = await change(); await db.SaveChangesAsync(ct);
            beforeCommit?.Invoke();
            await tx.CommitAsync(ct); return result;
        }
        finally
        {
            command.CommandText = "SELECT RELEASE_LOCK('SistemaDocumentos.catalogos')";
            try { if (taken) await command.ExecuteScalarAsync(CancellationToken.None); }
            finally { await db.Database.CloseConnectionAsync(); }
        }
    }
    private async Task AuditAsync(string entity, long id, string action, object details, CancellationToken ct) =>
        db.Bitacoras.Add(new Bitacora { UsuarioId = await users.GetRequiredUserIdAsync(ct), Entidad = entity, EntidadId = id.ToString(),
            Accion = action, CreadoEn = DateTime.UtcNow, DatosNuevos = JsonSerializer.Serialize(new { Resultado = "Correcto", Datos = details }) });
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static void Validate(InstitucionDatosRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.Nombre)) throw PlantillasApiException.BadRequest("El nombre institucional es obligatorio.");
    }
    private static InstitucionVersion Version(InstitucionDatosRequest r, int number, long? logo) => new()
    { Numero = number, Nombre = r.Nombre.Trim(), Siglas = Clean(r.Siglas), Direccion = Clean(r.Direccion),
      Correo = Clean(r.Correo), Telefono = Clean(r.Telefono), LogoRecursoId = logo, CreadoEn = DateTime.UtcNow };

    public async Task<InstitucionAdministrativaDto> CreateInstitutionAsync(InstitucionDatosRequest r, CancellationToken ct)
    {
        Validate(r);
        var id = await WriteAsync(async () => {
            var entity = new Institucion { CreadoEn = DateTime.UtcNow, Versiones = [Version(r, 1, null)] };
            db.Instituciones.Add(entity); await db.SaveChangesAsync(ct);
            await AuditAsync("Institucion", entity.Id, "InstitucionCreada", new { Version = 1 }, ct); return entity.Id;
        }, ct); return await InstitutionAsync(id, ct);
    }
    public async Task<InstitucionAdministrativaDto> NewInstitutionVersionAsync(long id, InstitucionDatosRequest r, CancellationToken ct)
    {
        Validate(r);
        await WriteAsync(async () => {
            var institution = await db.Instituciones.Include(x => x.Versiones).SingleOrDefaultAsync(x => x.Id == id, ct)
                ?? throw PlantillasApiException.NotFound("La institución no existe.");
            if (!institution.Activa) throw PlantillasApiException.Conflict("Activa la institución antes de crear una versión.");
            var last = institution.Versiones.MaxBy(x => x.Numero)!;
            if (r.VersionEsperada != last.Numero) throw PlantillasApiException.Conflict("La institución cambió; recarga su última versión.");
            institution.Versiones.Add(Version(r, last.Numero + 1, last.LogoRecursoId));
            await AuditAsync("Institucion", id, "InstitucionVersionCreada", new { Version = last.Numero + 1 }, ct); return id;
        }, ct); return await InstitutionAsync(id, ct);
    }
    public async Task SetInstitutionStateAsync(long id, bool active, CancellationToken ct) =>
        _ = await WriteAsync(async () => {
            var entity = await db.Instituciones.FindAsync([id], ct) ?? throw PlantillasApiException.NotFound("La institución no existe.");
            entity.Activa = active; await AuditAsync("Institucion", id, "InstitucionEstado", new { Activa = active }, ct); return id;
        }, ct);
    public async Task<InstitucionAdministrativaDto> LogoAsync(long id, IFormFile file, int expected, CancellationToken ct)
    {
        var resource = await logos.SaveAsync(file, ct);
        var commitAttempted = false;
        try
        {
            await WriteAsync(async () => {
                var institution = await db.Instituciones.Include(x => x.Versiones).SingleOrDefaultAsync(x => x.Id == id, ct)
                    ?? throw PlantillasApiException.NotFound("La institución no existe.");
                var last = institution.Versiones.MaxBy(x => x.Numero)!;
                if (!institution.Activa || expected != last.Numero) throw PlantillasApiException.Conflict("La institución está inactiva o cambió; recarga antes de cambiar el logo.");
                db.Recursos.Add(resource); await db.SaveChangesAsync(ct);
                institution.Versiones.Add(Version(new(last.Nombre, last.Siglas, last.Direccion, last.Correo, last.Telefono), last.Numero + 1, resource.Id));
                await AuditAsync("Institucion", id, "InstitucionLogoVersionCreada", new { Version = last.Numero + 1 }, ct); return id;
            }, ct, () => commitAttempted = true);
        }
        // COMMIT may have succeeded even if its acknowledgement was lost. Do not
        // delete an image which can already be referenced by a confirmed version.
        catch { if (!commitAttempted) logos.Cleanup(resource); throw; }
        return await InstitutionAsync(id, ct);
    }
    public async Task<byte[]> ReadLogoAsync(long institutionId, int number, CancellationToken ct)
    {
        var version = await db.InstitucionVersiones.AsNoTracking().Include(x => x.LogoRecurso)
            .SingleOrDefaultAsync(x => x.InstitucionId == institutionId && x.Numero == number, ct);
        if (version?.LogoRecurso is null) throw PlantillasApiException.NotFound("La versión no tiene logo.");
        return await logos.ReadAsync(version.LogoRecurso, ct);
    }
    private async Task ValidateTypeAsync(long id, TipoDatosRequest r, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(r.Nombre)) throw PlantillasApiException.BadRequest("El nombre del tipo es obligatorio.");
        FolioFormato.Validate(r.Prefijo, r.Formato);
        if (await db.TipoDocumentoVersiones.AnyAsync(x => x.TipoDocumentoId != id && x.Prefijo == r.Prefijo, ct))
            throw PlantillasApiException.Conflict("El prefijo está reservado por otro tipo, incluso si es histórico.");
    }
    private static TipoDocumentoVersion TypeVersion(TipoDatosRequest r, int number) => new()
    { Numero = number, Nombre = r.Nombre.Trim(), Descripcion = Clean(r.Descripcion), Prefijo = r.Prefijo,
      Formato = r.Formato, CreadoEn = DateTime.UtcNow };
    public async Task<TipoAdministrativoDto> CreateTypeAsync(CrearTipoRequest r, CancellationToken ct)
    {
        if (!Regex.IsMatch(r.Codigo ?? "", @"\A[A-Z][A-Z0-9]{0,39}\z")) throw PlantillasApiException.BadRequest("La clave estable usa A-Z y 0-9, máximo 40 caracteres.");
        var id = await WriteAsync(async () => {
            await ValidateTypeAsync(0, r.Datos, ct); await EnsureInstitutionActiveAsync(r.InstitucionId, ct);
            if (await db.TiposDocumento.AnyAsync(x => x.Codigo == r.Codigo, ct)) throw PlantillasApiException.Conflict("La clave ya existe.");
            var entity = new TipoDocumento { Codigo = r.Codigo!, InstitucionId = r.InstitucionId, Configuraciones = [TypeVersion(r.Datos, 1)] };
            db.TiposDocumento.Add(entity); await db.SaveChangesAsync(ct);
            await AuditAsync("TipoDocumento", entity.Id, "TipoDocumentoCreado", new { Version = 1 }, ct); return entity.Id;
        }, ct); return await TypeAsync(id, ct);
    }
    public async Task<TipoAdministrativoDto> NewTypeVersionAsync(long id, TipoDatosRequest r, CancellationToken ct)
    {
        await WriteAsync(async () => {
            var entity = await db.TiposDocumento.Include(x => x.Configuraciones).SingleOrDefaultAsync(x => x.Id == id, ct)
                ?? throw PlantillasApiException.NotFound("El tipo no existe.");
            if (!entity.Activo || entity.InstitucionId is null) throw PlantillasApiException.Conflict("El tipo está inactivo o su institución histórica es ambigua.");
            await EnsureInstitutionActiveAsync(entity.InstitucionId.Value, ct); await ValidateTypeAsync(id, r, ct);
            var last = entity.Configuraciones.MaxBy(x => x.Numero)!;
            if (last.Numero != r.VersionEsperada) throw PlantillasApiException.Conflict("La configuración cambió; recarga la última versión.");
            entity.Configuraciones.Add(TypeVersion(r, last.Numero + 1));
            await AuditAsync("TipoDocumento", id, "TipoDocumentoVersionFolio", new { Version = last.Numero + 1, r.Prefijo, r.Formato }, ct); return id;
        }, ct); return await TypeAsync(id, ct);
    }
    public async Task SetTypeStateAsync(long id, bool active, CancellationToken ct) =>
        _ = await WriteAsync(async () => {
            var entity = await db.TiposDocumento.FindAsync([id], ct) ?? throw PlantillasApiException.NotFound("El tipo no existe.");
            entity.Activo = active; await AuditAsync("TipoDocumento", id, "TipoDocumentoEstado", new { Activo = active }, ct); return id;
        }, ct);
    public async Task EnsureInstitutionActiveAsync(long id, CancellationToken ct)
    {
        var institution = await db.Instituciones.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw PlantillasApiException.NotFound("La institución no existe.");
        if (!institution.Activa) throw PlantillasApiException.Conflict("La institución está inactiva.");
    }
    public async Task<TipoDocumentoVersion> ValidateBindingAsync(long typeId, long institutionVersionId, CancellationToken ct)
    {
        var institution = await db.InstitucionVersiones.AsNoTracking().Include(x => x.Institucion).Include(x => x.LogoRecurso)
            .SingleOrDefaultAsync(x => x.Id == institutionVersionId, ct) ?? throw PlantillasApiException.NotFound("La versión institucional no existe.");
        var type = await Types.SingleOrDefaultAsync(x => x.Id == typeId, ct) ?? throw PlantillasApiException.NotFound("El tipo no existe.");
        if (!institution.Institucion.Activa || !type.Activo) throw PlantillasApiException.Conflict("La institución o el tipo están inactivos.");
        if (type.InstitucionId != institution.InstitucionId) throw PlantillasApiException.BadRequest("El tipo no pertenece a la institución seleccionada.");
        var config = type.Configuraciones.MaxBy(x => x.Numero) ?? throw PlantillasApiException.Conflict("El tipo no tiene configuración.");
        FolioFormato.Validate(config.Prefijo, config.Formato);
        if (institution.LogoRecurso is not null) await logos.ReadAsync(institution.LogoRecurso, ct);
        return config;
    }
    public async Task ValidatePublishedAsync(PublicacionPlantilla publication, bool locked, CancellationToken ct)
    {
        var version = publication.PlantillaVersion;
        if (locked) await LockBindingAsync(version.TipoDocumentoId, version.InstitucionVersion.InstitucionId, ct);
        await ValidateBindingAsync(version.TipoDocumentoId, version.InstitucionVersionId, ct);
        if (publication.TipoDocumentoVersion.TipoDocumentoId != version.TipoDocumentoId)
            throw PlantillasApiException.Conflict("La publicación tiene una configuración de tipo inconsistente.");
        FolioFormato.Validate(publication.TipoDocumentoVersion.Prefijo, publication.TipoDocumentoVersion.Formato);
    }
    public async Task LockBindingAsync(long typeId, long institutionId, CancellationToken ct)
    {
        // Lecturas actuales, no el snapshot anterior de Repeatable Read; serializan
        // desactivaciones con la confirmación sin tocar las referencias históricas.
        var institution = (await db.Instituciones.FromSqlInterpolated($"SELECT * FROM `Institucion` WHERE `Id`={institutionId} FOR SHARE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        var type = (await db.TiposDocumento.FromSqlInterpolated($"SELECT * FROM `TipoDocumento` WHERE `Id`={typeId} FOR SHARE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        if (institution?.Activa != true || type?.Activo != true) throw PlantillasApiException.Conflict("La institución o el tipo están inactivos.");
    }
    private static InstitucionAdministrativaDto Map(Institucion x) => new(x.Id, x.Activa, x.CreadoEn,
        x.Versiones.OrderByDescending(v => v.Numero).Select(v => new InstitucionVersionDto(v.Id, v.Numero, v.Nombre, v.Siglas, v.Direccion, v.Correo, v.Telefono, v.LogoRecursoId.HasValue, v.CreadoEn)).ToArray());
    private static TipoAdministrativoDto Map(TipoDocumento x) => new(x.Id, x.InstitucionId, x.Codigo, x.Activo,
        x.Configuraciones.OrderByDescending(v => v.Numero).Select(v => new TipoVersionDto(v.Id, v.Numero, v.Nombre, v.Descripcion, v.Prefijo, v.Formato, v.CreadoEn)).ToArray());
}
