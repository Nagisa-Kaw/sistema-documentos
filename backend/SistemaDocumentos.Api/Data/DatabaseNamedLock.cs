using System.Data.Common;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace SistemaDocumentos.Api.Data;

// El llamador abre la conexión antes de adquirir y la conserva hasta liberar.
internal sealed class DatabaseNamedLock : IAsyncDisposable
{
    private readonly DbCommand command;
    private readonly bool postgres;
    private bool acquired;

    public DatabaseNamedLock(ApplicationDbContext db, string name)
    {
        postgres = db.Database.IsNpgsql();
        command = db.Database.GetDbConnection().CreateCommand();
        var parameter = command.CreateParameter();
        parameter.ParameterName = "name";
        parameter.Value = name;
        command.Parameters.Add(parameter);
    }

    public async Task<bool> TryAcquireAsync(int seconds, CancellationToken ct)
    {
        if (!postgres)
        {
            command.CommandText = "SELECT GET_LOCK(@name, @seconds)";
            var timeoutParameter = command.CreateParameter();
            timeoutParameter.ParameterName = "seconds";
            timeoutParameter.Value = seconds;
            command.Parameters.Add(timeoutParameter);
            return acquired = Convert.ToInt32(await command.ExecuteScalarAsync(ct)) == 1;
        }

        command.CommandText = "SELECT pg_try_advisory_lock(hashtextextended(@name, 0))";
        var wait = Stopwatch.StartNew();
        var timeout = TimeSpan.FromSeconds(seconds);
        do
        {
            if (await command.ExecuteScalarAsync(ct) is true)
                return acquired = true;
            var remaining = timeout - wait.Elapsed;
            if (remaining <= TimeSpan.Zero) break;
            await Task.Delay(TimeSpan.FromMilliseconds(Math.Min(100, remaining.TotalMilliseconds)), ct);
        } while (wait.Elapsed < timeout);
        return false;
    }

    public async ValueTask DisposeAsync()
    {
        await using var ownedCommand = command;
        if (!acquired) return;
        command.CommandText = postgres
            ? "SELECT pg_advisory_unlock(hashtextextended(@name, 0))"
            : "SELECT RELEASE_LOCK(@name)";
        await command.ExecuteScalarAsync(CancellationToken.None);
    }
}
