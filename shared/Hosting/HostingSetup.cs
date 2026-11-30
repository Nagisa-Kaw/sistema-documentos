using System.Net;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;

namespace SistemaDocumentos.Hosting;

public static class HostingSetup
{
    public static bool ValidOrigin(string? value, bool https)
        => Uri.TryCreate(value, UriKind.Absolute, out var u) && (https ? u.Scheme == "https" : u.Scheme is "http" or "https")
           && u.AbsolutePath == "/" && string.IsNullOrEmpty(u.UserInfo) && string.IsNullOrEmpty(u.Query) && string.IsNullOrEmpty(u.Fragment)
           && !value.Contains('*');

    public static void Require(bool condition, string key)
    { if (!condition) throw new InvalidOperationException($"Configuración inválida o ausente: {key}. Consulta el checklist de instalación."); }

    public static void ProbeDirectory(string path)
    {
        // Solo este archivo aleatorio se crea/borra; nunca se toca un recurso del usuario.
        var probe = Path.Combine(path, ".sistemadocs-health-" + Guid.NewGuid().ToString("N"));
        using var stream = new FileStream(probe, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        stream.WriteByte(42); stream.Position = 0;
        if (stream.ReadByte() != 42) throw new IOException("Storage probe failed");
    }

    public static bool IsWithin(string path, string parent) => Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar)
        .StartsWith(Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    public static void ExternalDirectory(string path, IWebHostEnvironment env, string key)
    {
        Require(Path.IsPathFullyQualified(path) && Directory.Exists(path), key);
        Require(!Path.GetFullPath(path).Equals(Path.GetPathRoot(Path.GetFullPath(path)), StringComparison.OrdinalIgnoreCase), key);
        Require(!IsWithin(path, env.ContentRootPath) && !Path.GetFullPath(path).Equals(Path.GetFullPath(env.ContentRootPath), StringComparison.OrdinalIgnoreCase), key);
        for (var ancestor = new DirectoryInfo(env.ContentRootPath); ancestor != null; ancestor = ancestor.Parent)
            if (Directory.Exists(Path.Combine(ancestor.FullName, ".git")) || File.Exists(Path.Combine(ancestor.FullName, ".git")))
                Require(!IsWithin(path, ancestor.FullName) && !path.Equals(ancestor.FullName, StringComparison.OrdinalIgnoreCase), key);
        for (var dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
            Require((dir.Attributes & FileAttributes.ReparsePoint) == 0, key + " (sin enlaces/junctions)");
        try { ProbeDirectory(path); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Require(false, key + " (lectura/escritura)"); }
    }

    public static void AddOperationalHosting(this WebApplicationBuilder builder, bool api)
    {
        var production = !builder.Environment.IsDevelopment();
        var config = builder.Configuration;
        var security = config.GetSection("Security").Get<SecurityOptions>() ?? new();
        var keys = config.GetSection("DataProtection").Get<KeyRingOptions>() ?? new();
        var proxy = config.GetSection("Proxy").Get<ProxyOptions>() ?? new();
        var traffic = config.GetSection("Traffic").Get<TrafficOptions>() ?? new();
        var uploads = config.GetSection("Uploads").Get<UploadOptions>() ?? new();
        Require(security.CookieHours is >= 1 and <= 24, "Security:CookieHours");
        Require(proxy.ForwardLimit is >= 1 and <= 5, "Proxy:ForwardLimit");
        Require(new[] { traffic.LoginPerMinute, traffic.ValidationPerMinute, traffic.ApiValidationPerMinute, traffic.HealthPerMinute }.All(x => x is >= 1 and <= 1000), "Traffic");
        Require(uploads.RequestBytes is >= 1024 and <= 40 * 1024 * 1024 && uploads.MultipartBytes is >= 1024 and <= 6 * 1024 * 1024, "Uploads");
        if (production)
        {
            Require(!string.IsNullOrWhiteSpace(config["AllowedHosts"]) && !config["AllowedHosts"]!.Contains('*'), "AllowedHosts");
            Require(!string.Equals(config["ASPNETCORE_FORWARDEDHEADERS_ENABLED"], "true", StringComparison.OrdinalIgnoreCase), "No usar ASPNETCORE_FORWARDEDHEADERS_ENABLED; configurar Proxy");
        }
        builder.Services.Configure<SecurityOptions>(config.GetSection("Security"));
        builder.Services.Configure<KeyRingOptions>(config.GetSection("DataProtection"));
        builder.Services.Configure<TrafficOptions>(config.GetSection("Traffic"));
        builder.Services.Configure<UploadOptions>(config.GetSection("Uploads"));
        var protection = builder.Services.AddDataProtection().SetApplicationName("SistemaDocumentos");
        if (production || !string.IsNullOrWhiteSpace(keys.KeysPath))
        {
            ExternalDirectory(keys.KeysPath, builder.Environment, "DataProtection:KeysPath");
            protection.PersistKeysToFileSystem(new DirectoryInfo(keys.KeysPath));
            if (keys.ProtectionMode == "Dpapi" && OperatingSystem.IsWindows()) protection.ProtectKeysWithDpapi();
            else if (keys.ProtectionMode == "DpapiMachine" && OperatingSystem.IsWindows()) protection.ProtectKeysWithDpapi(protectToLocalMachine: true);
            else if (keys.ProtectionMode == "Certificate" && !string.IsNullOrWhiteSpace(keys.CertificateThumbprint)) protection.ProtectKeysWithCertificate(keys.CertificateThumbprint);
            else Require(false, "DataProtection:ProtectionMode (Dpapi/DpapiMachine Windows o Certificate)");
        }
        builder.Services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardLimit = proxy.ForwardLimit;
            o.ForwardedHeaders = proxy.KnownProxies.Length + proxy.KnownNetworks.Length == 0 ? ForwardedHeaders.None : ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.KnownProxies.Clear();
#if NET10_0_OR_GREATER
            o.KnownIPNetworks.Clear();
            foreach (var net in proxy.KnownNetworks) { Require(System.Net.IPNetwork.TryParse(net, out var parsed) && parsed.PrefixLength > 0, "Proxy:KnownNetworks"); o.KnownIPNetworks.Add(parsed); }
#else
            o.KnownNetworks.Clear();
            foreach (var net in proxy.KnownNetworks) { Require(System.Net.IPNetwork.TryParse(net, out var parsed) && parsed.PrefixLength > 0, "Proxy:KnownNetworks"); o.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(parsed.BaseAddress, parsed.PrefixLength)); }
#endif
            foreach (var ip in proxy.KnownProxies) { Require(IPAddress.TryParse(ip, out _), "Proxy:KnownProxies"); o.KnownProxies.Add(IPAddress.Parse(ip)); }
        });
        builder.Services.Configure<CookieAuthenticationOptions>(Microsoft.AspNetCore.Identity.IdentityConstants.ApplicationScheme, o =>
        {
            o.Cookie.HttpOnly = true; o.Cookie.SameSite = SameSiteMode.Lax;
            o.Cookie.SecurePolicy = production ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
            o.ExpireTimeSpan = TimeSpan.FromHours(security.CookieHours); o.SlidingExpiration = security.SlidingExpiration;
        });
        builder.Services.AddAntiforgery(o => { o.Cookie.HttpOnly = true; o.Cookie.SecurePolicy = production ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest; });
        builder.Services.Configure<Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions>(o => o.Limits.MaxRequestBodySize = uploads.RequestBytes);
        builder.Services.Configure<Microsoft.AspNetCore.Builder.IISServerOptions>(o => o.MaxRequestBodySize = uploads.RequestBytes);
        builder.Services.Configure<FormOptions>(o => { o.MultipartBodyLengthLimit = uploads.MultipartBytes; o.MemoryBufferThreshold = 64 * 1024; });
        builder.Services.AddHsts(o => { o.MaxAge = TimeSpan.FromDays(180); o.IncludeSubDomains = false; });
        builder.Services.AddHttpsRedirection(o => { if (production) o.HttpsPort = 443; });
        builder.Services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = 429;
            o.OnRejected = async (ctx, ct) => { ctx.HttpContext.Response.Headers.RetryAfter = "60"; await ctx.HttpContext.Response.WriteAsJsonAsync(new { title = "Demasiadas solicitudes", status = 429, correlationId = ctx.HttpContext.TraceIdentifier }, ct); };
            void Limit(string name, int count) => o.AddPolicy(name, ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = count, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            Limit("auth-login", traffic.LoginPerMinute); Limit("validacion-web", traffic.ValidationPerMinute);
            Limit("validacion-publica", traffic.ApiValidationPerMinute); Limit("health", traffic.HealthPerMinute);
        });
        builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
        builder.Logging.AddFilter("Microsoft.AspNetCore.Routing.EndpointMiddleware", LogLevel.Warning);
        builder.Logging.AddFilter("Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware", LogLevel.None);
        builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);
        if (production)
        {
            // EF puede incluir SQL, nombres de BD y parámetros en fallos; las señales sanitizadas se emiten arriba de EF.
            builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.None);
            builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.None);
            builder.Logging.AddFilter("Microsoft.Hosting.Lifetime", LogLevel.None);
            builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.None);
            // Los scopes HTTP del framework contienen RequestPath, que puede incluir el token QR.
            // La correlación se añade como propiedad explícita de nuestros eventos sanitizados.
            builder.Logging.ClearProviders(); builder.Logging.AddJsonConsole(o => { o.IncludeScopes = false; o.TimestampFormat = "O"; o.UseUtcTimestamp = true; });
        }
        ExternalHosting.AddFileLogging(builder);
    }

    public static void UseOperationalHosting(this WebApplication app, bool api)
    {
        app.UseForwardedHeaders();
        app.Use(async (ctx, next) =>
        {
            var incoming = ctx.Request.Headers["X-Correlation-ID"].ToString();
            ctx.TraceIdentifier = Regex.IsMatch(incoming, "^[a-zA-Z0-9-]{8,64}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50)) ? incoming : Guid.NewGuid().ToString("N");
            ctx.Response.Headers["X-Correlation-ID"] = ctx.TraceIdentifier;
            ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
            ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
            ctx.Response.Headers["X-Frame-Options"] = "DENY";
            ctx.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            ctx.Response.Headers["Content-Security-Policy"] = api ? "default-src 'none'; frame-ancestors 'none'" : "base-uri 'self'; object-src 'none'; frame-ancestors 'none'; form-action 'self'";
            // Política deliberadamente compatible: endurecer script/style requiere eliminar inline/CDN y probar Fabric.
            ctx.Response.OnStarting(() => { if (!ctx.Request.Path.StartsWithSegments("/lib") && !ctx.Request.Path.StartsWithSegments("/css") && !ctx.Request.Path.StartsWithSegments("/js")) ctx.Response.Headers.CacheControl = "no-store, private"; return Task.CompletedTask; });
            using var scope = app.Logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = ctx.TraceIdentifier });
            var started = Stopwatch.GetTimestamp();
            try { await next(ctx); }
            finally
            {
                // Usar nombre/tipo de endpoint, NUNCA path/query con tokens ni cuerpos/headers.
                if (ctx.Response.StatusCode >= 400 || !HttpMethods.IsGet(ctx.Request.Method))
                    app.Logger.LogInformation("Request {Method} endpoint {Endpoint} status {Status} elapsedMs {ElapsedMs} correlation {CorrelationId}", ctx.Request.Method,
                        ctx.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>()?.ControllerName ?? "infrastructure", ctx.Response.StatusCode, Stopwatch.GetElapsedTime(started).TotalMilliseconds, ctx.TraceIdentifier);
            }
        });
    }
}
