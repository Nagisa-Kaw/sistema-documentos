using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Data;

namespace SistemaDocumentos.Api.Services.Plantillas;

// All template writers share this lock. The lock is held until transaction commit/rollback.
internal static class PlantillaWriteLock
{
    public static async Task AcquireAsync(ApplicationDbContext db, long id, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null) throw new InvalidOperationException("Template lock requires a transaction.");
        var rows = await db.Plantillas.FromSqlInterpolated(db.SelectSql($"SELECT * FROM `Plantilla` WHERE `Id` = {id} FOR UPDATE"))
            .AsNoTracking().ToListAsync(ct);
        if (rows.Count == 0) throw PlantillasApiException.NotFound("La plantilla no existe.");
    }
}
