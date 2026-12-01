using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using Npgsql;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Documentos;

public sealed record DocumentoOperacionDto(Guid PreparacionId, string Estado, long? DocumentoId,
    bool PuedeReintentarMismaPreparacion, bool SinEmisionDefinitiva);

// Preparation ID is the immutable operation identity. The encrypted request survives
// API restarts. Only a row lock and the same issuance transaction can confirm a result.
public sealed class DocumentoOperationStore(ApplicationDbContext db, IDataProtectionProvider protection)
{
    private readonly IDataProtector protector = protection.CreateProtector("SistemaDocumentos.EmisionPreparada.v1");
    private DocumentoOperacion? locked;

    public async Task SaveAsync(DocumentoPreparation preparation, CancellationToken ct)
    {
        var institutionId = await db.PublicacionesPlantilla.Where(x => x.Id == preparation.PublicacionPlantillaId)
            .Select(x => (long?)x.PlantillaVersion.InstitucionVersion.InstitucionId).SingleOrDefaultAsync(ct)
            ?? throw PlantillasApiException.NotFound("La publicación no está disponible para esta institución.");
        var bytes = JsonSerializer.SerializeToUtf8Bytes(preparation);
        try
        {
            db.DocumentoOperaciones.Add(new DocumentoOperacion {
                Id = preparation.Id, UsuarioId = preparation.CreadoPorUsuarioId, InstitucionId = institutionId,
                PreparacionProtegida = Convert.ToBase64String(protector.Protect(bytes)),
                Huella = Convert.ToHexString(SHA256.HashData(bytes)),
                CreadoEn = preparation.CreadoEn, ExpiraEn = preparation.ExpiraEn });
            await db.SaveChangesAsync(ct);
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    public Task<DocumentoOperacion?> FindAsync(Guid id, string userId, CancellationToken ct) =>
        db.DocumentoOperaciones.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.UsuarioId == userId, ct);

    public DocumentoPreparation Read(DocumentoOperacion operation)
    {
        byte[]? bytes = null;
        try
        {
            bytes = protector.Unprotect(Convert.FromBase64String(operation.PreparacionProtegida));
            if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(operation.Huella, StringComparison.Ordinal))
                throw new CryptographicException();
            var value = JsonSerializer.Deserialize<DocumentoPreparation>(bytes) ?? throw new CryptographicException();
            if (value.Id != operation.Id || value.CreadoPorUsuarioId != operation.UsuarioId)
                throw new CryptographicException();
            return value;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or JsonException)
        {
            throw PlantillasApiException.Conflict("La preparación no se puede recuperar con las claves actuales. Conserva la operación y solicita revisión.");
        }
        finally { if (bytes is not null) CryptographicOperations.ZeroMemory(bytes); }
    }

    // Called after GeneratePreparedAsync begins its transaction. Concurrent confirmations
    // serialize in MySQL, including clients/processes which share no in-memory semaphore.
    public async Task<long?> LockForGenerationAsync(Guid id, string userId, CancellationToken ct)
    {
        var rows = await db.DocumentoOperaciones.FromSqlInterpolated(db.SelectSql($"SELECT * FROM `DocumentoOperacion` WHERE `Id`={id} AND `UsuarioId`={userId} FOR UPDATE")).AsNoTracking().ToListAsync(ct);
        locked = rows.SingleOrDefault() ?? throw PlantillasApiException.NotFound("La operación no existe para esta cuenta.");
        AttachFresh(locked);
        if (locked.DocumentoId is { } document) return document;
        if (locked.Estado != "Preparada" || locked.ExpiraEn <= DateTime.UtcNow)
            throw PlantillasApiException.Conflict("La operación expiró sin emisión o requiere revisión. Consulta su estado antes de continuar.");
        return null;
    }

    public void AttachConfirmed(Documento document)
    {
        if (locked is null || locked.UsuarioId != document.CreadoPorUsuarioId)
            throw new InvalidOperationException("Missing owned operation lock");
        locked.DocumentoId = document.Id;
        locked.Estado = "Confirmada";
    }

    public async Task<DocumentoOperacionDto> ReconcileAsync(Guid id, string userId, CancellationToken ct)
    {
        if (await FindAsync(id, userId, ct) is null)
            throw PlantillasApiException.NotFound("La operación no existe para esta cuenta; esto no confirma que una solicitud anterior haya fallado.");
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var rows = await db.DocumentoOperaciones.FromSqlInterpolated(db.SelectSql($"SELECT * FROM `DocumentoOperacion` WHERE `Id`={id} AND `UsuarioId`={userId} FOR UPDATE NOWAIT")).AsNoTracking().ToListAsync(ct);
            var operation = rows.Single();
            AttachFresh(operation);
            if (operation.DocumentoId is { } document)
            {
                await transaction.CommitAsync(ct);
                return new(id, "Confirmada", document, false, false);
            }
            if (operation.Estado == "ExpiradaSinEmision")
            {
                await transaction.CommitAsync(ct);
                return new(id, "ExpiradaSinEmision", null, false, true);
            }
            if (operation.Estado != "Preparada")
            {
                await transaction.CommitAsync(ct);
                return new(id, "RequiereRevision", null, false, false);
            }
            // A held generation lock would return EnProceso. Once acquired here, an
            // expired identity cannot be used by a delayed confirmation to emit later.
            if (operation.ExpiraEn <= DateTime.UtcNow)
            {
                operation.Estado = "ExpiradaSinEmision";
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return new(id, "ExpiradaSinEmision", null, false, true);
            }
            if (operation.Estado != "Preparada")
            {
                await transaction.CommitAsync(ct);
                return new(id, "RequiereRevision", null, false, false);
            }
            await transaction.CommitAsync(ct);
            return new(id, "Preparada", null, true, false);
        }
        catch (System.Data.Common.DbException ex) when (ex is MySqlException { Number: 3572 }
            or PostgresException { SqlState: PostgresErrorCodes.LockNotAvailable })
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return new(id, "EnProceso", null, false, false);
        }
    }

    private void AttachFresh(DocumentoOperacion operation)
    {
        var old = db.DocumentoOperaciones.Local.SingleOrDefault(x => x.Id == operation.Id);
        if (old is not null) db.Entry(old).State = EntityState.Detached;
        db.Attach(operation);
    }
}
