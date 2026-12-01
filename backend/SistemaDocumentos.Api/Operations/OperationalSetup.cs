using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MySqlConnector;
using Npgsql;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Services.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;
using SistemaDocumentos.Hosting;

namespace SistemaDocumentos.Api.Operations;

public static class OperationalSetup
{
    public static void ConfigureDatabaseAndStorage(WebApplicationBuilder builder)
    {
        var c = builder.Configuration;
        var production = !builder.Environment.IsDevelopment();
        var connection = c.GetConnectionString("DefaultConnection");
        HostingSetup.Require(!string.IsNullOrWhiteSpace(connection), "ConnectionStrings:DefaultConnection");
        var provider = c["Database:Provider"] ?? "MySql";
        var postgres = provider.Equals("PostgreSql", StringComparison.OrdinalIgnoreCase);
        HostingSetup.Require(postgres || provider.Equals("MySql", StringComparison.OrdinalIgnoreCase), "Database:Provider (MySql o PostgreSql)");
        try
        {
            if (postgres)
            {
                var parsed = new NpgsqlConnectionStringBuilder(connection!);
                HostingSetup.Require(!string.IsNullOrWhiteSpace(parsed.Host) && !string.IsNullOrWhiteSpace(parsed.Database)
                    && !string.IsNullOrWhiteSpace(parsed.Username) && !parsed.Multiplexing
                    && (!production || (!string.IsNullOrWhiteSpace(parsed.Password) && parsed.SslMode == SslMode.VerifyFull)),
                    "ConnectionStrings:DefaultConnection (PostgreSQL; en producción requiere SSL Mode=VerifyFull)");
                var postgresConnection = parsed.ConnectionString;
                builder.Services.AddDbContext<ApplicationDbContext, PostgreSqlDbContext>(options =>
                    PostgreSqlDbContext.Configure(options, postgresConnection));
            }
            else
            {
                var parsed = new MySqlConnectionStringBuilder(connection!);
                HostingSetup.Require(!string.IsNullOrWhiteSpace(parsed.Server) && !string.IsNullOrWhiteSpace(parsed.Database) && !string.IsNullOrWhiteSpace(parsed.UserID) && (!production || !string.IsNullOrWhiteSpace(parsed.Password)), "ConnectionStrings:DefaultConnection");
                builder.Services.AddDbContext<ApplicationDbContext>(options =>
                    options.UseMySql(connection, new MySqlServerVersion(new Version(8, 0, 0))));
            }
        }
        catch (ArgumentException) { HostingSetup.Require(false, "ConnectionStrings:DefaultConnection (formato)"); }
        var docs = c.GetSection("Documentos").Get<DocumentosOptions>() ?? new();
        HostingSetup.Require(HostingSetup.ValidOrigin(docs.PublicBaseUrl, production), "Documentos:PublicBaseUrl");
        HostingSetup.Require(docs.MaxPdfBytes is >= 1024 and <= UploadOptions.PdfBytes && docs.PreparacionMinutos is >= 1 and <= 30, "Documentos:límites");
        var templates = c.GetSection("Plantillas").Get<PlantillasOptions>() ?? new();
        HostingSetup.Require(templates.MaxDesignBytes is >= 1024 and <= 15 * 1024 * 1024 && (!production || !templates.AllowIntegrationUserFallback), "Plantillas:límites/fallback");
        var origins = c.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        HostingSetup.Require(origins.Length > 0 && origins.All(x => HostingSetup.ValidOrigin(x, production) && !x.EndsWith('/')), "Cors:AllowedOrigins");
        builder.Services.Configure<StorageOptions>(c.GetSection("Storage"));
        builder.Services.AddSingleton<ResourceStorage>();
        builder.Services.AddHostedService<PendingFileCleanup>();
        builder.Services.AddScoped<OperationalReadiness>();
    }

    public static void MapOperationalHealth(this WebApplication app)
    {
        app.MapGet("/health/live", () => Results.Json(new { status = "Healthy" })).AllowAnonymous().RequireRateLimiting("health");
        app.MapGet("/health/ready", async (OperationalReadiness service, CancellationToken ct) =>
        {
            var state = await service.CheckAsync(ct);
            return Results.Json(new { status = state.Ready ? "Healthy" : "Unhealthy" }, statusCode: state.Ready ? 200 : 503);
        }).AllowAnonymous().RequireRateLimiting("health");
    }
}

public sealed record ReadinessState(bool DatabaseAvailable, bool StorageAvailable, bool KeyRingAvailable, bool? PendingMigrations, bool RendererAvailable)
{
    public bool Ready => DatabaseAvailable && StorageAvailable && KeyRingAvailable && PendingMigrations == false && RendererAvailable;
}

public sealed class OperationalReadiness(ApplicationDbContext db, ResourceStorage storage, IOptions<KeyRingOptions> keyRing,
    IHttpContextAccessor accessor, ILogger<OperationalReadiness> logger, SistemaDocumentos.Api.Services.Rendering.IDocumentPdfRenderer renderer)
{
    public async Task<ReadinessState> CheckAsync(CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        bool database = false, files = false, keys = string.IsNullOrWhiteSpace(keyRing.Value.KeysPath); bool? migrations = null;
        try { database = await db.Database.CanConnectAsync(timeout.Token); if (database) migrations = (await db.Database.GetPendingMigrationsAsync(timeout.Token)).Any(); }
        catch (Exception e) when (e is not OutOfMemoryException) { logger.LogWarning("Database readiness unavailable ({ErrorType}) correlation {CorrelationId}", e.GetType().Name, accessor.HttpContext?.TraceIdentifier); }
        try { HostingSetup.ProbeDirectory(storage.RootPath); files = true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { logger.LogWarning("Storage readiness unavailable ({ErrorType}) correlation {CorrelationId}", e.GetType().Name, accessor.HttpContext?.TraceIdentifier); }
        if (!keys)
            try { HostingSetup.ProbeDirectory(keyRing.Value.KeysPath); keys = true; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { logger.LogWarning("Key ring readiness unavailable ({ErrorType}) correlation {CorrelationId}", e.GetType().Name, accessor.HttpContext?.TraceIdentifier); }
        if (!database || !files || !keys || migrations != false) logger.LogWarning("Readiness failed database={Database} storage={Storage} keys={Keys} pendingMigrations={Pending} correlation {CorrelationId}", database, files, keys, migrations, accessor.HttpContext?.TraceIdentifier);
        var render = await renderer.CheckAsync(ct);
        return new(database, files, keys, migrations, render.Available);
    }
}
