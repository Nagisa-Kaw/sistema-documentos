using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Documentos;
using SistemaDocumentos.Api.Models.Plantillas;
using SistemaDocumentos.Api.Services.Plantillas;
using SistemaDocumentos.Api.Services.Firmantes;
using SistemaDocumentos.Api.Models.Firmantes;

namespace SistemaDocumentos.Api.Services.Documentos;

public sealed class DocumentosService(
    ApplicationDbContext dbContext,
    CurrentUserAccessor currentUser,
    DisenoStorage disenoStorage,
    DocumentoStorage documentoStorage,
    DocumentoPreparationStore preparationStore,
    DocumentoOperationStore operationStore,
    DocumentoDesignResolver designResolver,
    FolioGenerator folioGenerator,
    IOptions<DocumentosOptions> optionsAccessor, FirmanteDesignResolver signers, CatalogosService catalogs,
    SistemaDocumentos.Api.Services.Rendering.IDocumentPdfRenderer renderer, IHttpContextAccessor http)
{
    private static readonly HashSet<string> AutomaticKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "FOLIO", "NUMERO_DOCUMENTO", "QR", "INSTITUCION", "SIGLAS_INSTITUCION", "TIPO_DOCUMENTO"
    };

    private readonly DocumentosOptions options = optionsAccessor.Value;

    internal async Task ValidatePreviewBindingsAsync(long publicationId, CancellationToken ct)
    {
        var publication = await PublicationQuery().SingleOrDefaultAsync(x => x.Id == publicationId && x.Activa, ct)
            ?? throw PlantillasApiException.NotFound("La publicación no está disponible.");
        using var source = await disenoStorage.ReadAsync(publication.PlantillaVersion.DisenoRecurso.Uri, ct);
        DocumentDesignVariables.RequireAssociated(source.RootElement,
            publication.PlantillaVersion.Variables.Select(x => x.Variable.Clave), AutomaticKeys);
    }

    // Preview de una fila, sin reservar folio/token ni guardar Documento/Recurso.
    internal async Task<DocumentoPreparadoDto> PreviewValuesAsync(long publicationId, Dictionary<string, string?> input, CancellationToken ct)
    {
        _ = await currentUser.GetRequiredUserIdAsync(ct);
        var publication = await PublicationQuery().SingleOrDefaultAsync(x => x.Id == publicationId && x.Activa, ct)
            ?? throw PlantillasApiException.NotFound("La publicación no está disponible.");
        await catalogs.ValidatePublishedAsync(publication, false, ct);
        using var source = await disenoStorage.ReadAsync(publication.PlantillaVersion.DisenoRecurso.Uri, ct);
        DocumentDesignVariables.RequireAssociated(source.RootElement,
            publication.PlantillaVersion.Variables.Select(x => x.Variable.Clave), AutomaticKeys);
        var signed = await signers.ResolveAsync(source.RootElement, publication.PlantillaVersionId, publication.PlantillaVersion.InstitucionVersionId, ct);
        var values = input.ToDictionary(x => x.Key, x => x.Value ?? "", StringComparer.OrdinalIgnoreCase);
        values["FOLIO"] = "VISTA PREVIA"; values["NUMERO_DOCUMENTO"] = "VISTA PREVIA";
        values["INSTITUCION"] = publication.PlantillaVersion.InstitucionVersion.Nombre; values["SIGLAS_INSTITUCION"] = publication.PlantillaVersion.InstitucionVersion.Siglas ?? "";
        values["TIPO_DOCUMENTO"] = publication.TipoDocumentoVersion.Nombre;
        var url = options.PublicBaseUrl.TrimEnd('/') + "/Validacion/Documento/preview-sin-emision"; values["QR"] = url;
        return new(Guid.Empty, "VISTA PREVIA", "SIN CODIGO OFICIAL", url, publication.PlantillaVersion.AnchoPt,
            publication.PlantillaVersion.AltoPt, designResolver.Resolve(signed.Diseno, values, url, preview: true), DateTime.UtcNow.AddMinutes(5));
    }

    public async Task<IReadOnlyList<PublicacionGeneracionDto>> GetPublicationsAsync(CancellationToken cancellationToken)
    {
        var publications = await PublicationQuery()
            .Where(x => x.Activa && x.PlantillaVersion.InstitucionVersion.Institucion.Activa && x.PlantillaVersion.TipoDocumento.Activo)
            .OrderBy(x => x.PlantillaVersion.Plantilla.Nombre)
            .ThenByDescending(x => x.PlantillaVersion.Numero)
            .ToListAsync(cancellationToken);

        return publications.Select(MapPublication).ToList();
    }

    public async Task<DocumentoPreparadoDto> PrepareAsync(PrepararDocumentoRequest request, CancellationToken cancellationToken)
    {
        var (dto, preparation) = await PrepareCoreAsync(request, cancellationToken);
        await operationStore.SaveAsync(preparation, cancellationToken);
        preparationStore.Save(preparation);
        return dto;
    }

    internal async Task<(DocumentoPreparadoDto Dto, DocumentoPreparation Preparation)> PrepareCoreAsync(
        PrepararDocumentoRequest request, CancellationToken cancellationToken)
    {
        var publication = await PublicationQuery()
            .SingleOrDefaultAsync(x => x.Id == request.PublicacionPlantillaId, cancellationToken)
            ?? throw PlantillasApiException.NotFound("La publicación seleccionada no existe.");

        if (!publication.Activa)
        {
            throw PlantillasApiException.Conflict("La publicación seleccionada ya no está activa.");
        }

        await catalogs.ValidatePublishedAsync(publication, false, cancellationToken);
        var userId = await currentUser.GetRequiredUserIdAsync(cancellationToken);
        using var designDocument = await disenoStorage.ReadAsync(publication.PlantillaVersion.DisenoRecurso.Uri, cancellationToken);
        DisenoStorage.Validate(designDocument.RootElement);
        DocumentDesignVariables.RequireAssociated(designDocument.RootElement,
            publication.PlantillaVersion.Variables.Select(x => x.Variable.Clave), AutomaticKeys);
        var signedDesign = await signers.ResolveAsync(designDocument.RootElement, publication.PlantillaVersionId,
            publication.PlantillaVersion.InstitucionVersionId, cancellationToken);

        var normalizedInput = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in request.Valores ?? []) normalizedInput[item.Key.Trim()] = item.Value;

        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var storedValues = new List<ValorDocumentoPreparado>();
        foreach (var association in publication.PlantillaVersion.Variables.OrderBy(x => x.Variable.Clave))
        {
            var variable = association.Variable;
            if (AutomaticKeys.Contains(variable.Clave)) continue;

            normalizedInput.TryGetValue(variable.Clave, out var supplied);
            var value = NormalizeValue(variable, supplied, association.ValorPredeterminado, association.Obligatoria);
            values[variable.Clave] = value ?? string.Empty;
            storedValues.Add(new ValorDocumentoPreparado(variable.Id, variable.Clave, variable.Tipo.ToString(), value));
        }

        var now = DateTime.UtcNow;
        var folio = await folioGenerator.NextAsync(
            publication.PlantillaVersion.TipoDocumentoId,
            publication.TipoDocumentoVersion.Prefijo,
            publication.TipoDocumentoVersion.Formato,
            now,
            cancellationToken);
        var validationCode = await GenerateUniqueValueAsync(24, false, cancellationToken);
        var qrToken = await GenerateUniqueValueAsync(32, true, cancellationToken);
        var validationUrl = $"{options.PublicBaseUrl.TrimEnd('/')}/Validacion/Documento/{qrToken}";

        values["FOLIO"] = folio;
        values["NUMERO_DOCUMENTO"] = folio;
        values["QR"] = validationUrl;
        values["INSTITUCION"] = publication.PlantillaVersion.InstitucionVersion.Nombre;
        values["SIGLAS_INSTITUCION"] = publication.PlantillaVersion.InstitucionVersion.Siglas ?? "";
        values["TIPO_DOCUMENTO"] = publication.TipoDocumentoVersion.Nombre;
        foreach (var association in publication.PlantillaVersion.Variables.Where(x => AutomaticKeys.Contains(x.Variable.Clave)))
        {
            storedValues.Add(new ValorDocumentoPreparado(
                association.VariableId,
                association.Variable.Clave,
                association.Variable.Tipo.ToString(),
                values[association.Variable.Clave]));
        }

        var resolvedDesign = designResolver.Resolve(signedDesign.Diseno, values, validationUrl);
        var preparationId = Guid.NewGuid();
        var expiresAt = now.AddMinutes(options.PreparacionMinutos);
        var preparation = new DocumentoPreparation(
            preparationId,
            publication.Id,
            publication.PlantillaVersionId,
            userId,
            folio,
            validationCode,
            qrToken,
            validationUrl,
            now,
            request.VenceEl?.ToUniversalTime(),
            storedValues,
            expiresAt, signedDesign.Firmas);

        return (new DocumentoPreparadoDto(
            preparationId,
            folio,
            validationCode,
            validationUrl,
            publication.PlantillaVersion.AnchoPt,
            publication.PlantillaVersion.AltoPt,
            resolvedDesign,
            expiresAt), preparation);
    }

    public async Task<DocumentoDto> GenerateAsync(GenerarDocumentoRequest request, CancellationToken cancellationToken)
    {
        var userId = await currentUser.GetRequiredUserIdAsync(cancellationToken);
        // El evento se confirma en la misma transacción que Documento/PDF. Permite recuperar
        // una respuesta perdida aunque el proceso ya no conserve la preparación en memoria.
        var confirmedId = await FindConfirmedPreparationAsync(request.PreparacionId, userId, cancellationToken);
        if (confirmedId.HasValue) return await GetAsync(confirmedId.Value, true, cancellationToken);
        var operation = await operationStore.FindAsync(request.PreparacionId, userId, cancellationToken);
        if (operation is not null)
        {
            if (operation.DocumentoId is { } existing) return await GetAsync(existing, true, cancellationToken);
            var preparation = operationStore.Read(operation);
            return await GeneratePreparedAsync(preparation, cancellationToken,
                ct => operationStore.LockForGenerationAsync(operation.Id, userId, ct), operationStore.AttachConfirmed);
        }
        var lease = await preparationStore.AcquireAsync(request.PreparacionId, userId, cancellationToken);
        try
        {
            if (lease.DocumentId is { } existing) return await GetAsync(existing, true, cancellationToken);
            var result = await GeneratePreparedAsync(lease.Preparation, cancellationToken);
            lease.DocumentId = result.Id;
            return result;
        }
        finally { lease.Gate.Release(); }
    }

    public async Task<DocumentoOperacionDto> ReconcileAsync(Guid id, CancellationToken ct) =>
        await operationStore.ReconcileAsync(id, await currentUser.GetRequiredUserIdAsync(ct), ct);

    private async Task<long?> FindConfirmedPreparationAsync(Guid preparationId, string userId, CancellationToken ct)
    {
        var marker = preparationId.ToString();
        FormattableString lookup = dbContext.Database.IsNpgsql()
            ? $"""
            SELECT * FROM sistemadocs."Bitacora"
            WHERE "UsuarioId" = {userId} AND "Entidad" = 'Documento'
                AND "Accion" = 'DocumentoRenderizadoServidor'
                AND "DatosNuevos" ->> 'Operacion' = {marker}
            """
            : (FormattableString)$"""
            SELECT * FROM `Bitacora`
            WHERE `UsuarioId` = {userId} AND `Entidad` = 'Documento'
                AND `Accion` = 'DocumentoRenderizadoServidor'
                AND JSON_UNQUOTE(JSON_EXTRACT(`DatosNuevos`, '$.Operacion')) = {marker}
            """;
        var events = await dbContext.Bitacoras.FromSqlInterpolated(lookup).AsNoTracking()
            .Select(x => new { x.EntidadId, x.DatosNuevos }).ToListAsync(ct);
        var candidates = new List<long>();
        foreach (var item in events)
        {
            try
            {
                using var data = JsonDocument.Parse(item.DatosNuevos!);
                if (data.RootElement.ValueKind == JsonValueKind.Object &&
                    data.RootElement.TryGetProperty("Operacion", out var operation) &&
                    operation.ValueKind == JsonValueKind.String && operation.TryGetGuid(out var id) && id == preparationId &&
                    long.TryParse(item.EntidadId, System.Globalization.NumberStyles.None, CultureInfo.InvariantCulture, out var documentId))
                    candidates.Add(documentId);
            }
            catch (JsonException) { /* Un evento histórico malformado no confirma una operación. */ }
        }
        if (candidates.Count == 0) return null;
        var confirmed = await dbContext.Documentos.AsNoTracking()
            .Where(x => x.CreadoPorUsuarioId == userId && candidates.Contains(x.Id))
            .Select(x => x.Id).ToListAsync(ct);
        if (confirmed.Count > 1)
            throw PlantillasApiException.Conflict("La operación tiene más de un resultado registrado. Contacta al administrador antes de volver a emitir.");
        return confirmed.Count == 1 ? confirmed[0] : null;
    }

    // Mismo núcleo transaccional para emisión individual y lotes. Los callbacks del lote
    // bloquean la fila antes de guardar y enlazan el resultado en la misma transacción.
    internal async Task<DocumentoDto> GeneratePreparedAsync(DocumentoPreparation preparation,
        CancellationToken cancellationToken, Func<CancellationToken, Task<long?>>? findExisting = null,
        Action<Documento>? attachDocument = null)
    {
        var currentUserId = await currentUser.GetRequiredUserIdAsync(cancellationToken);
        if (!string.Equals(currentUserId, preparation.CreadoPorUsuarioId, StringComparison.Ordinal))
        {
            throw PlantillasApiException.Unauthorized("La preparación pertenece a otro usuario.");
        }

        PdfPendiente? pending = null;
        var commitAttempted = false;
        long documentId;
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var existingId = findExisting is null ? null : await findExisting(cancellationToken);
            if (existingId.HasValue)
            {
                await transaction.CommitAsync(cancellationToken);
                return await GetAsync(existingId.Value, true, cancellationToken);
            }
            if (preparation.ExpiraEn <= DateTime.UtcNow)
                throw PlantillasApiException.Conflict("La preparación expiró. Vuelve a preparar el documento.");
            var publication = await PublicationQuery()
                .SingleOrDefaultAsync(x => x.Id == preparation.PublicacionPlantillaId, cancellationToken)
                ?? throw PlantillasApiException.NotFound("La publicación usada para preparar el documento ya no existe.");
            if (!publication.Activa || publication.PlantillaVersionId != preparation.PlantillaVersionId)
            {
                throw PlantillasApiException.Conflict("La publicación cambió o fue desactivada antes de completar la generación.");
            }
            await catalogs.ValidatePublishedAsync(publication, true, cancellationToken);
            await signers.RecheckAsync(publication.PlantillaVersionId, publication.PlantillaVersion.InstitucionVersionId,
                preparation.Firmas ?? [], cancellationToken);
            using var designDocument = await disenoStorage.ReadAsync(publication.PlantillaVersion.DisenoRecurso.Uri, cancellationToken);
            var signed = await signers.ResolveAsync(designDocument.RootElement, publication.PlantillaVersionId, publication.PlantillaVersion.InstitucionVersionId, cancellationToken);
            if (!(preparation.Firmas ?? []).SequenceEqual(signed.Firmas)) throw PlantillasApiException.Conflict("Los firmantes cambiaron respecto a la preparación.");
            var values = preparation.Valores.ToDictionary(x => x.Clave, x => x.Valor ?? "", StringComparer.OrdinalIgnoreCase);
            values["FOLIO"] = preparation.Folio; values["NUMERO_DOCUMENTO"] = preparation.Folio; values["QR"] = preparation.UrlValidacion;
            values["INSTITUCION"] = publication.PlantillaVersion.InstitucionVersion.Nombre;
            values["SIGLAS_INSTITUCION"] = publication.PlantillaVersion.InstitucionVersion.Siglas ?? "";
            values["TIPO_DOCUMENTO"] = publication.TipoDocumentoVersion.Nombre;
            var resolved = designResolver.Resolve(signed.Diseno, values, preparation.UrlValidacion);
            var rendered = await renderer.RenderAsync(new(preparation.Id, preparation.Folio, preparation.UrlValidacion,
                publication.PlantillaVersion.AnchoPt, publication.PlantillaVersion.AltoPt, resolved), cancellationToken);
            // Revalidar expiración al terminar: esperar capacidad no extiende una preparación.
            if (preparation.ExpiraEn <= DateTime.UtcNow) throw PlantillasApiException.Conflict("La preparación expiró durante el render.");
            pending = await documentoStorage.SavePendingAsync(preparation.Folio, rendered.Bytes,
                publication.PlantillaVersion.AnchoPt, publication.PlantillaVersion.AltoPt, cancellationToken,
                OficioDesignValidation.IsOficio(resolved) ? OficioDesignValidation.MaxPages : 1);

            var resource = new Recurso
            {
                NombreOriginal = pending.NombreOriginal,
                Uri = pending.Uri,
                Mime = "application/pdf",
                Bytes = pending.Bytes,
                Sha256 = pending.Sha256,
                CreadoEn = DateTime.UtcNow
            };
            dbContext.Recursos.Add(resource);
            await dbContext.SaveChangesAsync(cancellationToken);

            var document = new Documento
            {
                PublicacionPlantillaId = publication.Id,
                InstitucionId = publication.PlantillaVersion.InstitucionVersion.InstitucionId,
                CreadoPorUsuarioId = currentUserId,
                Estado = DocumentoEstados.Actual(EstadoDocumento.Vigente, preparation.VenceEl, preparation.CreadoEn),
                CreadoEn = preparation.CreadoEn,
                Datos = preparation.Valores.Select(value => new DocumentoDato
                {
                    VariableId = value.VariableId,
                    Valor = value.Valor
                }).ToList(),
                Emision = new EmisionDocumento
                {
                    Folio = preparation.Folio,
                    CodigoValidacion = preparation.CodigoValidacion,
                    TokenQr = preparation.TokenQr,
                    EmitidoEn = preparation.CreadoEn,
                    VenceEl = preparation.VenceEl,
                    PdfRecursoId = resource.Id
                }
            };
            dbContext.Documentos.Add(document);
            await dbContext.SaveChangesAsync(cancellationToken);
            documentId = document.Id;
            dbContext.Bitacoras.Add(new SistemaDocumentos.Api.Models.Firmantes.Bitacora {
                UsuarioId = currentUserId, Entidad = "Documento", EntidadId = documentId.ToString(), Accion = "DocumentoRenderizadoServidor", CreadoEn = DateTime.UtcNow,
                IP = http.HttpContext?.Connection.RemoteIpAddress?.ToString(),
                DatosNuevos = JsonSerializer.Serialize(new { Motor = rendered.Engine, Version = rendered.Version, Operacion = preparation.Id, DuracionMs = rendered.DurationMs })
            });
            dbContext.DocumentoFirmas.AddRange((preparation.Firmas ?? []).Select(x => new DocumentoFirma {
                DocumentoId = documentId, Marcador = x.Marcador, FirmaId = x.FirmaId, Orden = x.Orden, AplicadoEn = preparation.CreadoEn }));
            attachDocument?.Invoke(document);
            await dbContext.SaveChangesAsync(cancellationToken);

            documentoStorage.Promote(pending);
            // A transport failure after COMMIT is not proof of rollback. Preserve the
            // promoted PDF until reconciliation can establish the persisted outcome.
            commitAttempted = true;
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            try
            {
                await transaction.RollbackAsync(CancellationToken.None);
            }
            catch
            {
                // MySQL puede marcar la transacción como revertida automáticamente
                // tras un error. Se conserva la excepción original de la operación.
            }
            if (pending is not null && !commitAttempted) documentoStorage.Cleanup(pending);
            throw;
        }

        return await GetAsync(documentId, includeData: true, cancellationToken);
    }

    public async Task<IReadOnlyList<DocumentoDto>> GetAllAsync(string? search, string? state, CancellationToken cancellationToken)
    {
        var query = DocumentQuery();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Emision.Folio.Contains(term) ||
                x.PublicacionPlantilla.PlantillaVersion.Plantilla.Nombre.Contains(term) ||
                x.Datos.Any(d => d.Valor != null && d.Valor.Contains(term)));
        }

        var documents = await query.OrderByDescending(x => x.Emision.EmitidoEn).ToListAsync(cancellationToken);
        var mapped = documents.Select(x => MapDocument(x, x.PublicacionPlantilla, includeData: false));
        if (!string.IsNullOrWhiteSpace(state)) mapped = mapped.Where(x => x.Estado.Equals(state, StringComparison.OrdinalIgnoreCase));
        return mapped.ToList();
    }

    public async Task<DocumentoDto> GetAsync(long id, bool includeData, CancellationToken cancellationToken)
    {
        var document = await DocumentQuery().SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw PlantillasApiException.NotFound("El documento no existe.");
        return MapDocument(document, document.PublicacionPlantilla, includeData);
    }

    public async Task<DocumentoBaseDto> UseAsBaseAsync(long id, CancellationToken ct)
    {
        // Same consultation boundary as GetAsync; issuing policy is enforced on the dedicated endpoint.
        var original = await DocumentQuery().SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw PlantillasApiException.NotFound("El documento no existe.");
        var publication = await PublicationQuery().SingleAsync(x => x.Id == original.PublicacionPlantillaId, ct);
        if (!publication.Activa) throw PlantillasApiException.Conflict("La publicación original está inactiva. Selecciona una publicación vigente y captura sus datos; no se reactivará la anterior.");
        await catalogs.ValidatePublishedAsync(publication, false, ct);
        using var design = await disenoStorage.ReadAsync(publication.PlantillaVersion.DisenoRecurso.Uri, ct);
        await signers.ResolveAsync(design.RootElement, publication.PlantillaVersionId, publication.PlantillaVersion.InstitucionVersionId, ct);
        var user = await currentUser.GetRequiredUserIdAsync(ct);
        var values = original.Datos.Where(x => !AutomaticKeys.Contains(x.Variable.Clave) &&
            !x.Variable.Clave.Equals("FECHA", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(x => x.Variable.Clave, x => x.Valor, StringComparer.OrdinalIgnoreCase);
        dbContext.Bitacoras.Add(new Bitacora { UsuarioId = user, Accion = "DocumentoUsadoComoBase", Entidad = "Documento",
            UsuarioIdentificador = http.HttpContext?.User.Identity?.Name,
            EntidadId = id.ToString(), CreadoEn = DateTime.UtcNow, Detalle = "Captura independiente; no crea relación de reemisión/sustitución ni copia identidad documental." });
        await dbContext.SaveChangesAsync(ct);
        return new(id, original.Emision.Folio, publication.Id, values, "Nueva emisión independiente. Revisa los datos y la fecha; recibirá folio, QR, código y PDF nuevos.");
    }

    public async Task<IReadOnlyList<DocumentoDatoDto>> GetDataAsync(long id, CancellationToken cancellationToken)
    {
        if (!await dbContext.Documentos.AnyAsync(x => x.Id == id, cancellationToken))
        {
            throw PlantillasApiException.NotFound("El documento no existe.");
        }

        return await dbContext.DocumentoDatos.AsNoTracking()
            .Where(x => x.DocumentoId == id)
            .OrderBy(x => x.Variable.Clave)
            .Select(x => new DocumentoDatoDto(x.VariableId, x.Variable.Clave, x.Variable.Tipo.ToString(), x.Valor))
            .ToListAsync(cancellationToken);
    }

    public async Task<PdfExistente> GetPdfAsync(long id, CancellationToken cancellationToken)
    {
        var emission = await dbContext.EmisionesDocumento.AsNoTracking()
            .Include(x => x.PdfRecurso)
            .SingleOrDefaultAsync(x => x.DocumentoId == id, cancellationToken)
            ?? throw PlantillasApiException.NotFound("El documento no existe.");
        return documentoStorage.GetExisting(emission.PdfRecurso.Uri, emission.PdfRecurso.NombreOriginal, emission.PdfRecurso.Mime,
            emission.PdfRecurso.Bytes, emission.PdfRecurso.Sha256);
    }

    private IQueryable<PublicacionPlantilla> PublicationQuery() => dbContext.PublicacionesPlantilla
        .AsNoTracking()
        .Include(x => x.TipoDocumentoVersion)
        .Include(x => x.PlantillaVersion).ThenInclude(x => x.InstitucionVersion).ThenInclude(x => x.Institucion)
        .Include(x => x.PlantillaVersion).ThenInclude(x => x.Plantilla)
        .Include(x => x.PlantillaVersion).ThenInclude(x => x.TipoDocumento)
        .Include(x => x.PlantillaVersion).ThenInclude(x => x.DisenoRecurso)
        .Include(x => x.PlantillaVersion).ThenInclude(x => x.Variables).ThenInclude(x => x.Variable);

    private IQueryable<Documento> DocumentQuery() => dbContext.Documentos.AsNoTracking()
        .Include(x => x.PublicacionPlantilla).ThenInclude(x => x.TipoDocumentoVersion)
        .Include(x => x.Emision).ThenInclude(x => x.PdfRecurso)
        .Include(x => x.Datos).ThenInclude(x => x.Variable)
        .Include(x => x.PublicacionPlantilla).ThenInclude(x => x.PlantillaVersion).ThenInclude(x => x.Plantilla)
        .Include(x => x.PublicacionPlantilla).ThenInclude(x => x.PlantillaVersion).ThenInclude(x => x.TipoDocumento);

    private static PublicacionGeneracionDto MapPublication(PublicacionPlantilla publication) => new(
        publication.Id,
        publication.PlantillaVersion.PlantillaId,
        publication.PlantillaVersion.Plantilla.Nombre,
        publication.PlantillaVersionId,
        publication.PlantillaVersion.Numero,
        publication.TipoDocumentoVersion.Nombre,
        publication.PlantillaVersion.AnchoPt,
        publication.PlantillaVersion.AltoPt,
        publication.PlantillaVersion.Variables.OrderBy(x => x.Variable.Clave).Select(x => new VariableGeneracionDto(
            x.VariableId,
            x.Variable.Clave,
            x.Variable.Tipo.ToString(),
            x.Variable.Descripcion,
            x.Obligatoria,
            x.ValorPredeterminado,
            AutomaticKeys.Contains(x.Variable.Clave))).ToList());

    private static DocumentoDto MapDocument(Documento document, PublicacionPlantilla publication, bool includeData)
    {
        var data = document.Datos.OrderBy(x => x.Variable.Clave)
            .Select(x => new DocumentoDatoDto(x.VariableId, x.Variable.Clave, x.Variable.Tipo.ToString(), x.Valor)).ToList();
        var owner = data.FirstOrDefault(x => x.Clave.Equals("NOMBRE", StringComparison.OrdinalIgnoreCase))?.Valor;
        var state = DocumentoEstados.Actual(document.Estado, document.Emision.VenceEl, DateTime.UtcNow).ToString();
        return new DocumentoDto(
            document.Id,
            document.Emision.Folio,
            publication.TipoDocumentoVersion.Nombre,
            publication.PlantillaVersion.Plantilla.Nombre,
            publication.PlantillaVersion.Numero,
            string.IsNullOrWhiteSpace(owner) ? "Sin propietario" : owner,
            document.Emision.EmitidoEn,
            document.Emision.VenceEl,
            state,
            document.Emision.CodigoValidacion,
            $"/api/documentos/{document.Id}/pdf",
            includeData ? data : null);
    }

    private async Task<string> GenerateUniqueValueAsync(int byteCount, bool token, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var value = Convert.ToHexString(RandomNumberGenerator.GetBytes(byteCount)).ToLowerInvariant();
            var exists = token
                ? await dbContext.EmisionesDocumento.AnyAsync(x => x.TokenQr == value, cancellationToken)
                : await dbContext.EmisionesDocumento.AnyAsync(x => x.CodigoValidacion == value, cancellationToken);
            if (!exists) return value;
        }
        throw new InvalidOperationException("No fue posible crear un código de validación único.");
    }

    public static string? NormalizeValue(Variable variable, JsonElement supplied, string? defaultValue, bool required)
    {
        string? raw = supplied.ValueKind switch
        {
            JsonValueKind.String => supplied.GetString(),
            JsonValueKind.Number => supplied.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Null or JsonValueKind.Undefined => defaultValue,
            _ => throw PlantillasApiException.BadRequest($"El valor de {variable.Clave} debe ser un dato simple.")
        };
        raw = string.IsNullOrWhiteSpace(raw) ? defaultValue : raw.Trim();
        if (required && string.IsNullOrWhiteSpace(raw))
        {
            throw PlantillasApiException.BadRequest($"El valor {variable.Clave} es obligatorio.");
        }
        if (string.IsNullOrWhiteSpace(raw)) return null;

        return variable.Tipo switch
        {
            TipoVariable.Texto => raw,
            TipoVariable.Numero => NormalizeNumber(variable.Clave, raw),
            TipoVariable.Fecha => NormalizeDate(variable.Clave, raw),
            TipoVariable.Booleano => NormalizeBoolean(variable.Clave, raw),
            TipoVariable.Imagen or TipoVariable.Firma => throw PlantillasApiException.BadRequest(
                $"La captura dinámica de archivos para {variable.Clave} se implementará en una fase posterior."),
            TipoVariable.Qr => raw,
            _ => raw
        };
    }

    private static string NormalizeNumber(string key, string value)
    {
        // Créditos se expresan en puntos porcentuales: 70 y 70% significan 70, nunca 0.70.
        var credits = key.Equals("PORCENTAJE_CREDITOS", StringComparison.OrdinalIgnoreCase);
        if (credits && value.EndsWith('%')) value = value[..^1].TrimEnd();
        var style = credits ? NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint : NumberStyles.Number;
        if (!decimal.TryParse(value, style, CultureInfo.InvariantCulture, out var number) &&
            !decimal.TryParse(value, style, CultureInfo.GetCultureInfo("es-MX"), out number))
        {
            throw PlantillasApiException.BadRequest($"El valor {key} debe ser numérico.");
        }
        if (credits && (number < 0 || number > 100))
            throw PlantillasApiException.BadRequest($"El valor {key} debe estar entre 0 y 100.");
        return number.ToString(CultureInfo.InvariantCulture);
    }

    private static string NormalizeDate(string key, string value)
    {
        // La captura y el Excel de texto usan día/mes/año; ISO sigue siendo inequívoco.
        if (!DateTime.TryParse(value, CultureInfo.GetCultureInfo("es-MX"), DateTimeStyles.AllowWhiteSpaces, out var date) &&
            !DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out date))
        {
            throw PlantillasApiException.BadRequest($"El valor {key} debe ser una fecha válida.");
        }
        return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static string NormalizeBoolean(string key, string value)
    {
        if (bool.TryParse(value, out var boolean)) return boolean ? "true" : "false";
        if (value is "1" or "sí" or "si") return "true";
        if (value is "0" or "no") return "false";
        throw PlantillasApiException.BadRequest($"El valor {key} debe ser verdadero o falso.");
    }
}
