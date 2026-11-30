using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Plantillas;
using SistemaDocumentos.Api.Models.Firmantes;
using SistemaDocumentos.Api.Services.Firmantes;

namespace SistemaDocumentos.Api.Services.Plantillas;

public sealed class PlantillasService(
    ApplicationDbContext dbContext,
    CurrentUserAccessor currentUser,
    DisenoStorage storage, FirmanteDesignResolver signers, CatalogosService catalogs)
{
    public async Task<IReadOnlyCollection<PlantillaResumenDto>> ListAsync(CancellationToken cancellationToken)
    {
        var items = await dbContext.Plantillas.AsNoTracking()
            .Select(x => new
            {
                x.Id,
                x.Nombre,
                x.Descripcion,
                x.CreadoEn,
                TotalVersiones = x.Versiones.Count,
                UltimaVersion = x.Versiones.Select(v => (int?)v.Numero).Max()
            })
            .OrderByDescending(x => x.CreadoEn)
            .ToListAsync(cancellationToken);

        return items.Select(x => new PlantillaResumenDto(x.Id, x.Nombre, x.Descripcion, x.CreadoEn, x.TotalVersiones, x.UltimaVersion)).ToArray();
    }

    public async Task<JsonElement> PreviewOficioAsync(PreviewOficioRequest request, CancellationToken ct)
    {
        DisenoStorage.Validate(request.Diseno);
        if (!OficioDesignValidation.IsOficio(request.Diseno) || System.Text.Encoding.UTF8.GetByteCount(request.Diseno.GetRawText()) > 1024 * 1024)
            throw PlantillasApiException.BadRequest("La vista previa requiere un oficio válido (máximo 1 MB). No se emite un documento.");
        if (request.Valores is { } examples && (examples.Count > 200 || examples.Any(x =>
            x.Key.Length > 80 || x.Value is null || x.Value.Length > 2000)))
            throw PlantillasApiException.BadRequest("La vista previa admite hasta 200 valores de ejemplo, de máximo 2000 caracteres.");
        var institution = await dbContext.InstitucionVersiones.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.InstitucionVersionId, ct)
            ?? throw PlantillasApiException.BadRequest("Selecciona una versión institucional para la vista previa.");
        var resolved = await signers.PreviewAsync(request.Diseno, institution.Id, ct);
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in OficioDesignValidation.VariableKeys(request.Diseno)) values[key] = request.Valores?.GetValueOrDefault(key) ?? "Ejemplo " + key;
        values["FOLIO"] = values["NUMERO_DOCUMENTO"] = "VISTA PREVIA";
        values["INSTITUCION"] = institution.Nombre; values["SIGLAS_INSTITUCION"] = institution.Siglas ?? "";
        values["QR"] = "https://example.invalid/vista-previa";
        var preview = new Documentos.DocumentoDesignResolver().Resolve(resolved, values, values["QR"], preview: true);
        DisenoStorage.Validate(preview);
        return preview;
    }

    public async Task<PlantillaDto> GetAsync(long id, CancellationToken cancellationToken)
    {
        var template = await dbContext.Plantillas.AsNoTracking()
            .Include(x => x.Versiones).ThenInclude(x => x.Publicacion)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw PlantillasApiException.NotFound("La plantilla solicitada no existe.");

        return Map(template);
    }

    public async Task<PlantillaDto> CreateAsync(CrearPlantillaRequest request, CancellationToken cancellationToken)
    {
        var name = request.Nombre.Trim();
        if (name.Length == 0) throw PlantillasApiException.BadRequest("El nombre de la plantilla es obligatorio.");

        var userId = await currentUser.GetRequiredUserIdAsync(cancellationToken);
        var template = new Plantilla
        {
            Nombre = name,
            Descripcion = Clean(request.Descripcion),
            CreadoPorUsuarioId = userId,
            CreadoEn = DateTime.UtcNow
        };
        dbContext.Plantillas.Add(template);
        await dbContext.SaveChangesAsync(cancellationToken);
        return Map(template);
    }

    public async Task<IReadOnlyCollection<PlantillaVersionResumenDto>> ListVersionsAsync(long templateId, CancellationToken cancellationToken)
    {
        await EnsureTemplateExistsAsync(templateId, cancellationToken);
        var versions = await dbContext.PlantillaVersiones.AsNoTracking()
            .Include(x => x.Publicacion)
            .Where(x => x.PlantillaId == templateId)
            .OrderByDescending(x => x.Numero)
            .ToListAsync(cancellationToken);
        var authors = await dbContext.Users.AsNoTracking().Where(u => versions.Select(v => v.CreadoPorUsuarioId).Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.UserName, cancellationToken);
        return versions.Select(v => MapSummary(v) with { Autor = authors.GetValueOrDefault(v.CreadoPorUsuarioId) }).ToArray();
    }

    public async Task<PlantillaVersionDto> GetVersionAsync(long templateId, int number, CancellationToken cancellationToken)
    {
        var version = await FindVersionAsync(templateId, number, cancellationToken);
        return Map(version);
    }

    public async Task<PlantillaVersionDto> CreateVersionAsync(long templateId, CrearVersionPlantillaRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await PlantillaWriteLock.AcquireAsync(dbContext, templateId, cancellationToken);
        DisenoStorage.Validate(request.Diseno);
        await EnsureTemplateExistsAsync(templateId, cancellationToken);
        await EnsureCatalogsExistAsync(request.TipoDocumentoId, request.InstitucionVersionId, cancellationToken);
        var variables = NormalizeVariables(request.Variables ?? []);
        await EnsureVariablesExistAsync(variables.Select(x => x.VariableId), cancellationToken);

        if (await dbContext.PlantillaVersiones.AnyAsync(x => x.PlantillaId == templateId && x.Numero == request.Numero, cancellationToken))
        {
            throw PlantillasApiException.Conflict($"La versión {request.Numero} ya existe para esta plantilla.");
        }

        var userId = await currentUser.GetRequiredUserIdAsync(cancellationToken);
        DisenoGuardado? saved = null;
        try
        {
            variables = await IncludeOficioVariablesAsync(request.Diseno, variables, cancellationToken);
            saved = await storage.SaveAsync(templateId, request.Numero, request.Diseno, cancellationToken);
            var resource = CreateResource(saved);
            dbContext.Recursos.Add(resource);
            await dbContext.SaveChangesAsync(cancellationToken);

            var version = new PlantillaVersion
            {
                PlantillaId = templateId,
                Numero = request.Numero,
                TipoDocumentoId = request.TipoDocumentoId,
                InstitucionVersionId = request.InstitucionVersionId,
                DisenoRecursoId = resource.Id,
                AnchoPt = request.AnchoPt,
                AltoPt = request.AltoPt,
                CreadoPorUsuarioId = userId,
                CreadoEn = DateTime.UtcNow,
                NotasCambio = Clean(request.NotasCambio),
                Variables = variables.Select(x => new PlantillaVariable
                {
                    VariableId = x.VariableId,
                    Obligatoria = x.Obligatoria,
                    ValorPredeterminado = Clean(x.ValorPredeterminado)
                }).ToList()
            };
            dbContext.PlantillaVersiones.Add(version);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return await GetVersionAsync(templateId, request.Numero, cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            if (saved is not null) await storage.DeleteIfExistsAsync(saved.Uri);
            throw;
        }
    }

    public async Task<JsonElement> LoadDesignAsync(long templateId, int number, CancellationToken cancellationToken)
    {
        var version = await FindVersionAsync(templateId, number, cancellationToken);
        using var document = await storage.ReadAsync(version.DisenoRecurso.Uri, cancellationToken);
        return document.RootElement.Clone();
    }

    public async Task<PlantillaVersionDto> SaveDesignAsync(long templateId, int number, JsonElement design, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await PlantillaWriteLock.AcquireAsync(dbContext, templateId, cancellationToken);
        DisenoStorage.Validate(design);
        var version = await FindVersionAsync(templateId, number, cancellationToken, tracking: true);
        if (version.Publicacion is not null)
        {
            throw PlantillasApiException.Conflict("Una versión publicada es inmutable. Guarda una nueva versión para continuar editando.");
        }

        DisenoGuardado? saved = null;
        var oldResource = version.DisenoRecurso;
        try
        {
            saved = await storage.SaveAsync(templateId, number, design, cancellationToken);
            var newResource = CreateResource(saved);
            dbContext.Recursos.Add(newResource);
            await dbContext.SaveChangesAsync(cancellationToken);
            version.DisenoRecurso = newResource;
            version.AnchoPt = design.GetProperty("pageWidth").GetDecimal();
            version.AltoPt = design.GetProperty("pageHeight").GetDecimal();
            await dbContext.SaveChangesAsync(cancellationToken);
            dbContext.Recursos.Remove(oldResource);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            await storage.DeleteIfExistsAsync(oldResource.Uri);
            return await GetVersionAsync(templateId, number, cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            if (saved is not null) await storage.DeleteIfExistsAsync(saved.Uri);
            throw;
        }
    }

    public async Task<IReadOnlyCollection<VariablePlantillaDto>> ListVariablesAsync(long templateId, int number, CancellationToken cancellationToken)
    {
        var version = await FindVersionAsync(templateId, number, cancellationToken);
        return version.Variables.OrderBy(x => x.Variable.Clave).Select(MapVariable).ToArray();
    }

    public async Task<IReadOnlyCollection<VariablePlantillaDto>> AssociateVariablesAsync(long templateId, int number, AsociarVariablesRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await PlantillaWriteLock.AcquireAsync(dbContext, templateId, cancellationToken);
        var version = await FindVersionAsync(templateId, number, cancellationToken, tracking: true);
        if (version.Publicacion is not null)
        {
            throw PlantillasApiException.Conflict("No se pueden cambiar variables de una versión publicada.");
        }

        using var design = await storage.ReadAsync(version.DisenoRecurso.Uri, cancellationToken);
        var variables = NormalizeVariables(request.Variables);
        await EnsureVariablesExistAsync(variables.Select(x => x.VariableId), cancellationToken);
        variables = await IncludeOficioVariablesAsync(design.RootElement, variables, cancellationToken);
        dbContext.PlantillaVariables.RemoveRange(version.Variables);
        version.Variables = variables.Select(x => new PlantillaVariable
        {
            PlantillaVersionId = version.Id,
            VariableId = x.VariableId,
            Obligatoria = x.Obligatoria,
            ValorPredeterminado = Clean(x.ValorPredeterminado)
        }).ToList();
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await ListVariablesAsync(templateId, number, cancellationToken);
    }

    public async Task<PublicacionPlantillaDto> PublishAsync(long templateId, int number, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await PlantillaWriteLock.AcquireAsync(dbContext, templateId, cancellationToken);
        var version = await FindVersionAsync(templateId, number, cancellationToken, tracking: true);
        if (version.Publicacion is not null)
        {
            throw PlantillasApiException.Conflict("Esta versión ya fue publicada.");
        }

        await catalogs.LockBindingAsync(version.TipoDocumentoId, version.InstitucionVersion.InstitucionId, cancellationToken);
        var config = await catalogs.ValidateBindingAsync(version.TipoDocumentoId, version.InstitucionVersionId, cancellationToken);
        using var document = await storage.ReadAsync(version.DisenoRecurso.Uri, cancellationToken);
        DisenoStorage.Validate(document.RootElement);
        Documentos.DocumentDesignVariables.RequireAssociated(document.RootElement,
            version.Variables.Select(v => v.Variable.Clave),
            ["FOLIO", "NUMERO_DOCUMENTO", "QR", "INSTITUCION", "SIGLAS_INSTITUCION", "TIPO_DOCUMENTO"]);
        var objects = document.RootElement.GetProperty("canvas").GetProperty("objects");
        if (objects.GetArrayLength() == 0 && !OficioDesignValidation.IsOficio(document.RootElement))
        {
            throw PlantillasApiException.BadRequest("No se puede publicar una versión sin elementos en el lienzo.");
        }

        if (version.AnchoPt <= 0 || version.AltoPt <= 0 || string.IsNullOrWhiteSpace(version.Plantilla.Nombre))
        {
            throw PlantillasApiException.BadRequest("La versión no tiene los datos mínimos para publicarse.");
        }

        var bindings = await signers.ValidateAsync(document.RootElement, version.InstitucionVersionId, cancellationToken);
        if (OficioDesignValidation.IsOficio(document.RootElement))
        {
            var associated = version.Variables.Select(v => v.Variable.Clave).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (OficioDesignValidation.VariableKeys(document.RootElement).Any(key => !associated.Contains(key)))
                throw PlantillasApiException.BadRequest("Asocia las variables del oficio antes de publicar esta versión.");
            // Resolve controlled resources before publication too: a missing logo/signature must not be deferred to emission.
            await signers.PreviewAsync(document.RootElement, version.InstitucionVersionId, cancellationToken);
        }
        var userId = await currentUser.GetRequiredUserIdAsync(cancellationToken);
        var publication = new PublicacionPlantilla
        {
            TipoDocumentoVersionId = config.Id,
            PlantillaVersionId = version.Id,
            PublicadoPorUsuarioId = userId,
            PublicadaEn = DateTime.UtcNow,
            Activa = true
        };
        dbContext.PublicacionesPlantilla.Add(publication);
        dbContext.PlantillaFirmantes.AddRange(bindings.Select(x => new PlantillaFirmante {
            PlantillaVersionId = version.Id, Marcador = x.Marcador, FirmaId = x.FirmaId, Orden = x.Orden }));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PublicacionPlantillaDto(publication.Id, version.Id, version.Numero, userId, publication.PublicadaEn, publication.Activa);
    }

    public async Task<IReadOnlyCollection<VariableDto>> ListVariableCatalogAsync(CancellationToken cancellationToken)
    {
        var variables = await dbContext.Variables.AsNoTracking().OrderBy(x => x.Clave).ToListAsync(cancellationToken);
        return variables.Select(x => new VariableDto(x.Id, x.Clave, x.Tipo.ToString().ToUpperInvariant(), x.Descripcion, ParseOptionalJson(x.ConfiguracionJson))).ToArray();
    }

    public async Task<IReadOnlyCollection<CatalogoDto>> ListDocumentTypesAsync(CancellationToken cancellationToken) =>
        await dbContext.TiposDocumento.AsNoTracking().Where(x => x.Activo && x.Institucion != null && x.Institucion.Activa)
            .OrderBy(x => x.Codigo).Select(x => new CatalogoDto(x.Id, x.Configuraciones.OrderByDescending(v => v.Numero).First().Nombre, x.Codigo, x.InstitucionId)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyCollection<CatalogoDto>> ListInstitutionVersionsAsync(CancellationToken cancellationToken) =>
        await dbContext.InstitucionVersiones.AsNoTracking().Where(x => x.Institucion.Activa).OrderBy(x => x.Nombre).ThenByDescending(x => x.Numero)
            .Select(x => new CatalogoDto(x.Id, x.Nombre + " · v" + x.Numero, x.Siglas, x.InstitucionId)).ToListAsync(cancellationToken);

    private async Task<PlantillaVersion> FindVersionAsync(long templateId, int number, CancellationToken cancellationToken, bool tracking = false)
    {
        IQueryable<PlantillaVersion> query = dbContext.PlantillaVersiones
            .Include(x => x.Plantilla)
            .Include(x => x.TipoDocumento).ThenInclude(x => x.Configuraciones)
            .Include(x => x.InstitucionVersion)
            .Include(x => x.DisenoRecurso)
            .Include(x => x.Publicacion).ThenInclude(x => x!.TipoDocumentoVersion)
            .Include(x => x.Variables).ThenInclude(x => x.Variable)
            .AsSplitQuery();
        if (!tracking) query = query.AsNoTracking();
        return await query.SingleOrDefaultAsync(x => x.PlantillaId == templateId && x.Numero == number, cancellationToken)
            ?? throw PlantillasApiException.NotFound("La versión solicitada no existe para esta plantilla.");
    }

    private async Task EnsureTemplateExistsAsync(long id, CancellationToken cancellationToken)
    {
        if (!await dbContext.Plantillas.AnyAsync(x => x.Id == id, cancellationToken))
            throw PlantillasApiException.NotFound("La plantilla indicada no existe.");
    }

    private async Task EnsureCatalogsExistAsync(long typeId, long institutionVersionId, CancellationToken cancellationToken)
    {
        await catalogs.ValidateBindingAsync(typeId, institutionVersionId, cancellationToken);
    }

    private async Task EnsureVariablesExistAsync(IEnumerable<long> ids, CancellationToken cancellationToken)
    {
        var values = ids.Distinct().ToArray();
        if (values.Length == 0) return;
        var existing = await dbContext.Variables.AsNoTracking().Select(x => x.Id).ToListAsync(cancellationToken);
        if (values.Except(existing).Any()) throw PlantillasApiException.BadRequest("Una o más variables no existen.");
    }

    private static IReadOnlyCollection<AsociarVariableRequest> NormalizeVariables(IEnumerable<AsociarVariableRequest> values)
    {
        var result = values.ToArray();
        if (result.GroupBy(x => x.VariableId).Any(x => x.Count() > 1))
            throw PlantillasApiException.BadRequest("No se puede asociar la misma variable más de una vez.");
        return result;
    }

    // Free textual variables use the same catalog and PlantillaVariable, not a second resolver.
    private async Task<IReadOnlyCollection<AsociarVariableRequest>> IncludeOficioVariablesAsync(JsonElement design, IReadOnlyCollection<AsociarVariableRequest> supplied, CancellationToken ct)
    {
        var keys = OficioDesignValidation.VariableKeys(design);
        if (keys.Length == 0) return supplied;
        var catalog = await dbContext.Variables.ToListAsync(ct);
        foreach (var key in keys.Where(k => !catalog.Any(v => v.Clave.Equals(k, StringComparison.OrdinalIgnoreCase))))
        {
            var variable = new Variable { Clave = key, Tipo = TipoVariable.Texto, Descripcion = "Variable textual de plantilla de oficio" };
            catalog.Add(variable); dbContext.Variables.Add(variable);
        }
        await dbContext.SaveChangesAsync(ct);
        var bindings = supplied.ToDictionary(v => v.VariableId);
        foreach (var variable in catalog.Where(v => keys.Contains(v.Clave, StringComparer.OrdinalIgnoreCase)))
            bindings.TryAdd(variable.Id, new(variable.Id, true));
        return bindings.Values.ToArray();
    }

    private static Recurso CreateResource(DisenoGuardado value) => new()
    {
        NombreOriginal = value.NombreOriginal,
        Uri = value.Uri,
        Mime = "application/json",
        Bytes = value.Bytes,
        Sha256 = value.Sha256,
        CreadoEn = DateTime.UtcNow
    };

    private static PlantillaDto Map(Plantilla value) => new(value.Id, value.Nombre, value.Descripcion, value.CreadoPorUsuarioId, value.CreadoEn, value.Versiones.OrderByDescending(x => x.Numero).Select(MapSummary).ToArray());

    private static PlantillaVersionResumenDto MapSummary(PlantillaVersion value) => new(value.Id, value.Numero, value.CreadoEn, value.NotasCambio, value.AnchoPt, value.AltoPt, value.Publicacion is not null, value.Publicacion?.Activa == true, value.CreadoPorUsuarioId);

    private static PlantillaVersionDto Map(PlantillaVersion value) => new(
        value.Id, value.PlantillaId, value.Numero, value.TipoDocumentoId, value.Publicacion?.TipoDocumentoVersion.Nombre ?? value.TipoDocumento.Configuraciones.MaxBy(x => x.Numero)!.Nombre,
        value.InstitucionVersionId, value.InstitucionVersion.Nombre, value.DisenoRecursoId, MapResource(value.DisenoRecurso),
        value.AnchoPt, value.AltoPt, value.CreadoPorUsuarioId, value.CreadoEn, value.NotasCambio,
        value.Publicacion is not null, value.Publicacion?.Activa == true,
        value.Variables.OrderBy(x => x.Variable.Clave).Select(MapVariable).ToArray());

    private static RecursoDto MapResource(Recurso value) => new(
        value.Id, value.NombreOriginal, Path.GetFileName(value.Uri), Path.GetExtension(value.Uri).TrimStart('.').ToLowerInvariant(),
        value.Mime, value.Bytes, value.Uri, value.Sha256, value.CreadoEn);

    private static VariablePlantillaDto MapVariable(PlantillaVariable value) => new(
        value.VariableId, value.Variable.Clave, value.Variable.Tipo.ToString().ToUpperInvariant(), value.Obligatoria, value.ValorPredeterminado);

    private static JsonElement? ParseOptionalJson(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        using var document = JsonDocument.Parse(value);
        return document.RootElement.Clone();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
