using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Usuarios;

// Una transacción entre cuentas evita que dos administradores se eliminen el rol mutuamente.
// También coordina login/cambio de password con restablecimientos y desactivaciones.
public sealed class AccountWriteLock(ApplicationDbContext db)
{
    public async Task<T> RunAsync<T>(Func<Task<T>> operation, CancellationToken ct)
    {
        await db.Database.OpenConnectionAsync(ct);
        await using var command = db.Database.GetDbConnection().CreateCommand();
        var taken = false;
        try
        {
            command.CommandText = "SELECT GET_LOCK('SistemaDocumentos.usuarios',10)";
            taken = Convert.ToInt32(await command.ExecuteScalarAsync(ct)) == 1;
            if (!taken) throw PlantillasApiException.Conflict("La administración de cuentas está ocupada; intenta nuevamente.");
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var result = await operation();
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return result;
        }
        finally
        {
            try { if (taken) { command.CommandText = "SELECT RELEASE_LOCK('SistemaDocumentos.usuarios')"; await command.ExecuteScalarAsync(CancellationToken.None); } }
            finally { await db.Database.CloseConnectionAsync(); }
        }
    }
}
