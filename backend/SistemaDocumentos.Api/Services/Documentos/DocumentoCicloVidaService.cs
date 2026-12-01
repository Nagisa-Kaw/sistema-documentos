using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Documentos;
using SistemaDocumentos.Api.Models.Firmantes;
using SistemaDocumentos.Api.Services.Firmantes;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Documentos;

public sealed record ReemisionGuardada(DocumentoPreparadoDto Dto, DocumentoPreparation Preparation);

public sealed class DocumentoCicloVidaService(ApplicationDbContext db, DocumentosService documents,
    CurrentUserAccessor users, IHttpContextAccessor http)
{
    private async Task<Documento> LockAsync(long id, CancellationToken ct) =>
        (await db.Documentos.FromSqlInterpolated(db.SelectSql($"SELECT * FROM `Documento` WHERE `Id`={id} FOR UPDATE")).ToListAsync(ct)).SingleOrDefault()
        ?? throw PlantillasApiException.NotFound("El documento no existe.");

    private async Task<EstadoDocumento> StateAsync(Documento document, CancellationToken ct) =>
        DocumentoEstados.Actual(document.Estado,
            await db.EmisionesDocumento.Where(x => x.DocumentoId == document.Id).Select(x => x.VenceEl).SingleAsync(ct), DateTime.UtcNow);

    private void Audit(string user, long id, string action, object details) => db.Bitacoras.Add(new Bitacora
    {
        UsuarioId = user, Entidad = "Documento", EntidadId = id.ToString(), Accion = action,
        CreadoEn = DateTime.UtcNow, IP = http.HttpContext?.Connection.RemoteIpAddress?.ToString(),
        DatosNuevos = JsonSerializer.Serialize(new { Resultado = "Correcto", Datos = details })
    });

    private void Change(Documento document, EstadoDocumento state, string reason, string? observation, string user)
    {
        db.DocumentoEstadosHistorial.Add(new DocumentoEstadoHistorial
        {
            DocumentoId = document.Id, EstadoAnterior = EstadoDocumento.Vigente, EstadoNuevo = state,
            Motivo = reason, Observacion = observation?.Trim(), CambiadoPorUsuarioId = user, CambiadoEn = DateTime.UtcNow
        });
        document.Estado = state;
        Audit(user, document.Id, state == EstadoDocumento.Cancelado ? "DocumentoCancelado" : "DocumentoRevocado",
            new { EstadoAnterior = EstadoDocumento.Vigente.ToString(), EstadoNuevo = state.ToString(), Motivo = reason });
    }

    public async Task<DocumentoDto> ChangeAsync(long id, EstadoDocumento state, CambioEstadoRequest request, CancellationToken ct)
    {
        DocumentoEstados.ValidarMotivo(request.Motivo, request.Observacion);
        if (!request.Confirmado) throw PlantillasApiException.BadRequest("Confirma explícitamente la invalidación del documento.");
        var user = await users.GetRequiredUserIdAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var document = await LockAsync(id, ct);
        DocumentoEstados.ValidarTransicion(await StateAsync(document, ct), state);
        Change(document, state, request.Motivo, request.Observacion, user);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await documents.GetAsync(id, true, ct);
    }

    public async Task<ReemisionDatosDto> SourceAsync(long id, CancellationToken ct)
    {
        var doc = await documents.GetAsync(id, true, ct);
        var publication = await db.Documentos.Where(x => x.Id == id).Select(x => x.PublicacionPlantillaId).SingleAsync(ct);
        var successor = await db.DocumentoRelaciones.Where(x => x.DocumentoOrigenId == id)
            .Select(x => (long?)x.DocumentoDestinoId).SingleOrDefaultAsync(ct);
        return new(doc, publication, successor);
    }

    public async Task<ReemisionPreparadaDto> PrepareAsync(long id, ReemisionPrepararRequest request, CancellationToken ct)
    {
        if (request.Idempotencia == Guid.Empty || !request.Confirmado)
            throw PlantillasApiException.BadRequest("Se requiere identificador de operación y confirmación explícita.");
        DocumentoEstados.ValidarMotivo(request.Motivo, request.Observacion);
        if (request.VenceEl.HasValue && request.VenceEl.Value.ToUniversalTime() <= DateTime.UtcNow)
            throw PlantillasApiException.BadRequest("La reemisión debe tener vigencia futura o no tener vencimiento.");
        var user = await users.GetRequiredUserIdAsync(ct);
        var normalized = new { request.PublicacionPlantillaId,
            Valores = (request.Valores ?? []).OrderBy(x => x.Key, StringComparer.Ordinal).ToArray(),
            request.VenceEl, request.CancelarOriginal, request.Motivo, Observacion = request.Observacion?.Trim() };
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(normalized))));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var original = await LockAsync(id, ct);
        var existing = await db.ReemisionSolicitudes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.Idempotencia, ct);
        if (existing is not null)
        {
            if (existing.DocumentoOrigenId != id || existing.CreadoPorUsuarioId != user || existing.SolicitudHash != hash)
                throw PlantillasApiException.Conflict("El identificador de operación ya está asociado a otra solicitud. No reutilices una operación con datos diferentes.");
            var response = MapPreparation(existing);
            await tx.CommitAsync(ct); return response;
        }
        if (await db.DocumentoRelaciones.AnyAsync(x => x.DocumentoOrigenId == id, ct))
            throw PlantillasApiException.Conflict("Este documento ya tiene un sucesor. Continúa desde el documento más reciente.");
        if (request.CancelarOriginal) DocumentoEstados.ValidarTransicion(await StateAsync(original, ct), EstadoDocumento.Cancelado);
        var oldPublication = await db.PublicacionesPlantilla.Where(x => x.Id == original.PublicacionPlantillaId)
            .Select(x => new { x.PlantillaVersion.TipoDocumentoId, x.PlantillaVersion.InstitucionVersion.InstitucionId }).SingleAsync(ct);
        var newPublication = await db.PublicacionesPlantilla.Where(x => x.Id == request.PublicacionPlantillaId)
            .Select(x => new { x.PlantillaVersion.TipoDocumentoId, x.PlantillaVersion.InstitucionVersion.InstitucionId }).SingleOrDefaultAsync(ct)
            ?? throw PlantillasApiException.NotFound("La publicación seleccionada no existe.");
        if (oldPublication.TipoDocumentoId != newPublication.TipoDocumentoId || oldPublication.InstitucionId != newPublication.InstitucionId)
            throw PlantillasApiException.BadRequest("La nueva publicación debe corresponder al mismo tipo de documento e institución.");
        var prepared = await documents.PrepareCoreAsync(new(request.PublicacionPlantillaId, request.Valores, request.VenceEl), ct);
        var operation = new ReemisionSolicitud
        {
            Id = request.Idempotencia, DocumentoOrigenId = id, CreadoPorUsuarioId = user, SolicitudHash = hash,
            CancelarOriginal = request.CancelarOriginal, Motivo = request.Motivo, Observacion = request.Observacion?.Trim(),
            CreadoEn = DateTime.UtcNow, ExpiraEn = prepared.Preparation.ExpiraEn,
            PreparacionJson = JsonSerializer.Serialize(new ReemisionGuardada(prepared.Dto, prepared.Preparation))
        };
        db.ReemisionSolicitudes.Add(operation);
        Audit(user, id, "ReemisionPreparada", new { request.CancelarOriginal, request.Motivo });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return new(operation.Id, prepared.Dto, null);
    }

    private static ReemisionPreparadaDto MapPreparation(ReemisionSolicitud operation)
    {
        if (operation.DocumentoDestinoId.HasValue) return new(operation.Id, null, operation.DocumentoDestinoId);
        if (operation.ExpiraEn <= DateTime.UtcNow || operation.PreparacionJson is null)
            throw PlantillasApiException.Conflict("La preparación expiró. Inicia una nueva operación; el documento original no cambió.");
        return new(operation.Id, JsonSerializer.Deserialize<ReemisionGuardada>(operation.PreparacionJson)!.Dto, null);
    }

    public async Task<ReemisionPreparadaDto> GetOperationAsync(long id, Guid operationId, CancellationToken ct) =>
        MapPreparation(await OwnedOperationAsync(id, operationId, ct));

    private async Task<ReemisionSolicitud> OwnedOperationAsync(long id, Guid operationId, CancellationToken ct)
    {
        var user = await users.GetRequiredUserIdAsync(ct);
        return await db.ReemisionSolicitudes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == operationId && x.DocumentoOrigenId == id && x.CreadoPorUsuarioId == user, ct)
            ?? throw PlantillasApiException.NotFound("La operación no existe para tu sesión.");
    }

    public async Task<DocumentoDto> ConfirmAsync(long id, ReemisionConfirmarRequest request, CancellationToken ct)
    {
        var snapshot = await OwnedOperationAsync(id, request.Idempotencia, ct);
        if (snapshot.DocumentoDestinoId.HasValue) return await documents.GetAsync(snapshot.DocumentoDestinoId.Value, true, ct);
        MapPreparation(snapshot); // Vigencia antes de deserializar.
        var preparation = JsonSerializer.Deserialize<ReemisionGuardada>(snapshot.PreparacionJson!)!;
        Documento? original = null;
        ReemisionSolicitud? operation = null;
        return await documents.GeneratePreparedAsync(preparation.Preparation, ct,
            async token =>
            {
                original = await LockAsync(id, token);
                operation = (await db.ReemisionSolicitudes.FromSqlInterpolated(db.SelectSql($"SELECT * FROM `ReemisionSolicitud` WHERE `Id`={request.Idempotencia} FOR UPDATE")).ToListAsync(token)).Single();
                if (operation.DocumentoDestinoId.HasValue) return operation.DocumentoDestinoId;
                if (operation.ExpiraEn <= DateTime.UtcNow || request.PreparacionId != preparation.Preparation.Id)
                    throw PlantillasApiException.Conflict("La preparación no corresponde o expiró.");
                if (await db.DocumentoRelaciones.AnyAsync(x => x.DocumentoOrigenId == id, token))
                    throw PlantillasApiException.Conflict("Otro proceso ya creó un sucesor para este documento.");
                if (operation.CancelarOriginal) DocumentoEstados.ValidarTransicion(await StateAsync(original, token), EstadoDocumento.Cancelado);
                if (DocumentoEstados.Actual(EstadoDocumento.Vigente, preparation.Preparation.VenceEl, DateTime.UtcNow) != EstadoDocumento.Vigente)
                    throw PlantillasApiException.Conflict("La vigencia de la nueva emisión ya terminó; vuelve a preparar.");
                return null;
            }, document =>
            {
                if (operation!.CancelarOriginal) Change(original!, EstadoDocumento.Cancelado, operation.Motivo, operation.Observacion, operation.CreadoPorUsuarioId);
                var relation = operation.CancelarOriginal ? TipoRelacionDocumento.Sustituye : TipoRelacionDocumento.Reemite;
                db.DocumentoRelaciones.Add(new DocumentoRelacion { DocumentoOrigenId = id, DocumentoDestinoId = document.Id,
                    TipoRelacion = relation, CreadoEn = DateTime.UtcNow, CreadoPorUsuarioId = operation.CreadoPorUsuarioId });
                operation.DocumentoDestinoId = document.Id;
                operation.PreparacionJson = null; // No duplicar tokens de una emisión confirmada.
                Audit(operation.CreadoPorUsuarioId, id, "DocumentoReemitido", new { DocumentoDestinoId = document.Id, Tipo = relation.ToString(), operation.Motivo });
            });
    }

    public async Task<DocumentoHistorialDto> HistoryAsync(long id, CancellationToken ct)
    {
        var document = await documents.GetAsync(id, true, ct);
        var admin = http.HttpContext?.User.IsInRole("Administrador") == true;
        var events = new List<DocumentoEventoDto> { new("Emitido", document.EmitidoEn, null, null, null, null, null, document.Folio) };
        var changes = await db.DocumentoEstadosHistorial.AsNoTracking().Include(x => x.Usuario).Where(x => x.DocumentoId == id).ToListAsync(ct);
        events.AddRange(changes.Select(x => new DocumentoEventoDto(x.EstadoNuevo.ToString(), x.CambiadoEn, x.EstadoAnterior.ToString(), x.EstadoNuevo.ToString(),
            DocumentoEstados.Motivos.GetValueOrDefault(x.Motivo, x.Motivo), admin ? x.Observacion : null, admin ? x.Usuario.UserName : null, null)));
        var signatures = await db.DocumentoFirmas.AsNoTracking().Include(x => x.Firma).ThenInclude(x => x.Firmante).ThenInclude(x => x.PersonaVersion)
            .Where(x => x.DocumentoId == id).OrderBy(x => x.Orden).ToListAsync(ct);
        events.AddRange(signatures.Select(x => new DocumentoEventoDto("Firma visual aplicada", x.AplicadoEn, null, null, null, null, null,
            $"{FirmantesService.FullName(x.Firma.Firmante.PersonaVersion)} · {x.Firma.Firmante.Cargo} · {x.Marcador}")));
        var relations = await db.DocumentoRelaciones.AsNoTracking().Where(x => x.DocumentoOrigenId == id || x.DocumentoDestinoId == id)
            .Select(x => new DocumentoRelacionDto(x.DocumentoOrigenId, x.Origen.Emision.Folio, x.DocumentoDestinoId, x.Destino.Emision.Folio, x.TipoRelacion.ToString(), x.CreadoEn)).ToListAsync(ct);
        var operations = await db.ReemisionSolicitudes.AsNoTracking().Include(x => x.Usuario)
            .Where(x => x.DocumentoDestinoId != null && (x.DocumentoOrigenId == id || x.DocumentoDestinoId == id)).ToListAsync(ct);
        foreach (var relation in relations)
        {
            var operation = operations.SingleOrDefault(x => x.DocumentoDestinoId == relation.DocumentoDestinoId);
            events.Add(new DocumentoEventoDto(relation.Tipo, relation.CreadoEn, null, null,
                operation is null ? null : DocumentoEstados.Motivos.GetValueOrDefault(operation.Motivo, operation.Motivo),
                admin ? operation?.Observacion : null, admin ? operation?.Usuario.UserName : null,
                $"{relation.FolioOrigen} → {relation.FolioDestino}"));
        }
        var queries = db.Validaciones.Where(x => x.DocumentoId == id);
        return new(document, events.OrderBy(x => x.Fecha).ToArray(), await queries.CountAsync(ct),
            await queries.Select(x => (DateTime?)x.ConsultadoEn).MaxAsync(ct), relations);
    }
}
