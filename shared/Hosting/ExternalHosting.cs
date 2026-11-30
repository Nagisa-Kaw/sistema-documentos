using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SistemaDocumentos.Hosting;

// The release contains no secret configuration. A separately ACL-protected, machine-DPAPI
// file is supplied by the operator. This does not replace Development User Secrets.
public static class ExternalHosting
{
    public static void Configure(WebApplicationBuilder builder, string defaultServiceName)
    {
        var path = builder.Configuration["sd-config"] ?? Environment.GetEnvironmentVariable("SISTEMADOCS_CONFIG");
        if (!string.IsNullOrWhiteSpace(path))
        {
            HostingSetup.Require(OperatingSystem.IsWindows(), "ExternalConfig:Windows");
            HostingSetup.Require(Path.IsPathFullyQualified(path) && File.Exists(path) &&
                !HostingSetup.IsWithin(path, builder.Environment.ContentRootPath) &&
                new FileInfo(path).Length is > 8 and <= 1024 * 1024, "ExternalConfig:archivo externo");
            for (var dir = new FileInfo(path).Directory; dir is not null; dir = dir.Parent)
                HostingSetup.Require((dir.Attributes & FileAttributes.ReparsePoint) == 0, "ExternalConfig:sin enlaces");
            HostingSetup.Require((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0, "ExternalConfig:sin enlaces");
            byte[]? plain = null;
            try
            {
                var bytes = File.ReadAllBytes(path);
                HostingSetup.Require(bytes.AsSpan(0, 8).SequenceEqual("SDCFG001"u8), "ExternalConfig:formato");
                if (OperatingSystem.IsWindows())
                    plain = ProtectedData.Unprotect(bytes[8..], Encoding.UTF8.GetBytes("SistemaDocumentos:external:v1"), DataProtectionScope.LocalMachine);
                using var json = JsonDocument.Parse(plain!);
                var settings = json.RootElement.GetProperty("settings").Deserialize<Dictionary<string, string>>()!;
                builder.Configuration.AddInMemoryCollection(settings.Select(x => new KeyValuePair<string, string?>(x.Key, x.Value)));
            }
            catch (Exception e) when (e is CryptographicException or JsonException or KeyNotFoundException or IOException)
            { throw new InvalidOperationException("No se pudo abrir la configuración externa protegida; verifica máquina, ACL y formato."); }
            finally { if (plain is not null) CryptographicOperations.ZeroMemory(plain); }
        }
        builder.Host.UseWindowsService(o => o.ServiceName = builder.Configuration["Operations:ServiceName"] ?? defaultServiceName);
    }

    public static void AddFileLogging(WebApplicationBuilder builder)
    {
        var logs = builder.Configuration["Operations:LogDirectory"];
        if (!string.IsNullOrWhiteSpace(logs))
        {
            HostingSetup.ExternalDirectory(logs, builder.Environment, "Operations:LogDirectory");
            builder.Logging.AddProvider(new OperationalFileLogger(logs));
        }
    }
}

// Only application events already sanitized by the services; no framework request scopes,
// EF SQL, exception stack, HTTP URLs or browser call logs are persisted here.
internal sealed class OperationalFileLogger(string directory) : ILoggerProvider
{
    private readonly string logDirectory = directory;
    private readonly object gate = new();
    public ILogger CreateLogger(string categoryName) => new FileLog(this, categoryName);
    public void Dispose() { }
    private sealed class FileLog(OperationalFileLogger owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => level >= LogLevel.Information && level != LogLevel.None && category.StartsWith("SistemaDocumentos.", StringComparison.Ordinal);
        public void Log<TState>(LogLevel level, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(level)) return;
            var row = JsonSerializer.Serialize(new { utc = DateTime.UtcNow, level = level.ToString(), category, eventId = eventId.Id,
                message = formatter(state, null), errorType = exception?.GetType().Name });
            lock (owner.gate) File.AppendAllText(Path.Combine(owner.logDirectory, $"application-{DateTime.UtcNow:yyyyMMdd}.jsonl"), row + Environment.NewLine);
        }
    }
}
