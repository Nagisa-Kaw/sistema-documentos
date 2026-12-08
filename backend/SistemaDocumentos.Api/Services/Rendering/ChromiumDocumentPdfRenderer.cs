using System.Diagnostics;
using System.Text.Json;
using System.Reflection;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Rendering;

// Un browser por proceso; cada documento usa contexto aislado y sin red.
public sealed class ChromiumDocumentPdfRenderer(IOptions<RenderingOptions> configured, IHttpContextAccessor accessor,
    ILogger<ChromiumDocumentPdfRenderer> logger) : BackgroundService, IDocumentPdfRenderer
{
    private readonly RenderingOptions options = configured.Value;
    private readonly SemaphoreSlim slots = new(configured.Value.MaxConcurrency);
    private readonly SemaphoreSlim launch = new(1), health = new(1);
    private IPlaywright? playwright;
    private IBrowser? browser;
    private bool available;
    private string version = "not-started";
    private int active, waiting, peak;
    private long completed, failed, totalTicks, maximumTicks;
    private DateTime checkedAt;
    private readonly string[] scripts = [Asset("fabric.js"), Asset("qrcode.js"), Asset("jspdf.js"), Asset("documento-layout.js"), Asset("oficio-layout.js"), Asset("documento-renderer.js")];
    public const string Engine = "Chromium/Fabric 7.4.0/jsPDF";
    private const string RendererVersion = "server-v3 / oficio-v1 / layout-v1 / Playwright 1.63.0";

    private static string Asset(string name)
    {
        using var stream = typeof(ChromiumDocumentPdfRenderer).Assembly.GetManifestResourceStream("Rendering." + name)
            ?? throw new InvalidOperationException("Falta un asset compilado del renderer.");
        using var reader = new StreamReader(stream); return reader.ReadToEnd();
    }

    private async Task<IBrowser> BrowserAsync(CancellationToken ct)
    {
        await launch.WaitAsync(ct);
        try
        {
            if (browser?.IsConnected == true) return browser;
            if (browser is not null) { try { await browser.CloseAsync(); } catch (PlaywrightException) { } browser = null; }
            playwright ??= await Playwright.CreateAsync().WaitAsync(ct);
            var environment = new Dictionary<string, string>();
            foreach (var key in new[] { "PATH", "SystemRoot", "WINDIR", "TEMP", "TMP", "USERPROFILE", "LOCALAPPDATA", "HOME", "LANG", "LC_ALL", "DISPLAY", "FONTCONFIG_PATH" })
                if (System.Environment.GetEnvironmentVariable(key) is { } value) environment[key] = value;
            var launching = playwright.Chromium.LaunchAsync(new()
            {
                Headless = true, Channel = "chromium", ChromiumSandbox = true,
                ExecutablePath = string.IsNullOrEmpty(options.ExecutablePath) ? null : options.ExecutablePath,
                Timeout = options.TimeoutSeconds * 1000, Env = environment
            });
            try { browser = await launching.WaitAsync(ct); }
            catch (OperationCanceledException) { _ = CloseLateBrowserAsync(launching); throw; }
            version = RendererVersion + " / Chromium " + browser.Version;
            return browser;
        }
        finally { launch.Release(); }
    }

    private async Task<IBrowserContext> ContextAsync(IBrowser engine, CancellationToken ct)
    {
        var creating = engine.NewContextAsync(new() { Offline = true, AcceptDownloads = false, ServiceWorkers = ServiceWorkerPolicy.Block,
            ViewportSize = new() { Width = 1000, Height = 1000 }, Locale = "es-MX", TimezoneId = "UTC" });
        IBrowserContext context;
        try { context = await creating.WaitAsync(ct); }
        catch (OperationCanceledException) { _ = CloseLateContextAsync(creating); throw; }
        try { await context.RouteAsync("**/*", route => route.AbortAsync()).WaitAsync(ct); return context; }
        catch { try { await context.CloseAsync().WaitAsync(TimeSpan.FromSeconds(5)); } catch (Exception e) when (e is PlaywrightException or System.TimeoutException) { } throw; }
    }

    private async Task<IPage> PageAsync(IBrowserContext context, CancellationToken ct, string[]? requiredFonts = null, string[]? usedFonts = null)
    {
        var page = await context.NewPageAsync().WaitAsync(ct);
        page.SetDefaultTimeout(options.TimeoutSeconds * 1000);
        await page.SetContentAsync("<!doctype html><meta charset='utf-8'><meta http-equiv='Content-Security-Policy' content=\"default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data:; font-src data:; connect-src 'none'; base-uri 'none'; form-action 'none'\"><title>Internal document renderer</title>").WaitAsync(ct);
        foreach (var script in scripts) await page.AddScriptTagAsync(new() { Content = script }).WaitAsync(ct);
        var fonts = requiredFonts ?? options.AllowedFonts;
        string[] load = [.. (usedFonts ?? Array.Empty<string>()).Concat(fonts).Distinct(StringComparer.Ordinal)];
        // Fuentes incluidas: solo las que usa el documento, como data: URLs (CSP sin red).
        await page.EvaluateAsync("async ([urls, fonts]) => { window.DocumentoLayout.setFontSource(f => urls[f]); await window.DocumentoLayout.ensureFonts(fonts); }",
            new object[] { FontCatalog.DataUrls(load), load }).WaitAsync(ct);
        var fontsAvailable = await page.EvaluateAsync<bool>("fonts => fonts.every(f=>window.DocumentoLayout.hasFont(f))", fonts).WaitAsync(ct);
        if (!fontsAvailable) throw PlantillasApiException.Conflict("Falta una fuente de la plantilla histórica. Revísala en una nueva versión; no se sustituirá silenciosamente.");
        return page;
    }

    public async Task<DocumentRenderResult> RenderAsync(DocumentRenderInput input, CancellationToken ct)
    {
        RenderDesignGuard.Validate(input, options);
        if (Interlocked.Increment(ref waiting) > options.MaxQueue) { Interlocked.Decrement(ref waiting); throw Unavailable("La cola de render está llena. Reintenta la misma preparación."); }
        var acquired = false;
        try { acquired = await slots.WaitAsync(TimeSpan.FromSeconds(options.QueueTimeoutSeconds), ct); }
        finally { Interlocked.Decrement(ref waiting); }
        if (!acquired) throw Unavailable("No hubo capacidad de render a tiempo. Reintenta la misma preparación.");
        var started = Stopwatch.GetTimestamp();
        var current = Interlocked.Increment(ref active); UpdateMax(ref peak, current);
        var correlation = accessor.HttpContext?.TraceIdentifier;
        logger.LogInformation("Render start operation {Operation} correlation {CorrelationId}", input.Operation, correlation);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
        IBrowserContext? context = null;
        try
        {
            var engine = await BrowserAsync(timeout.Token);
            context = await ContextAsync(engine, timeout.Token);
            // Los textos opt-in poseen fallback explícito compartido. Los históricos se revisan por objeto sin sustituirlos.
            var fonts = new HashSet<string>(StringComparer.Ordinal);
            var used = new HashSet<string>(StringComparer.Ordinal);
            void RequiredFonts(System.Text.Json.JsonElement node)
            {
                if (node.ValueKind == System.Text.Json.JsonValueKind.Array) { foreach (var child in node.EnumerateArray()) RequiredFonts(child); return; }
                if (node.ValueKind != System.Text.Json.JsonValueKind.Object) return;
                if (node.TryGetProperty("fontFamily", out var anyFont) && anyFont.ValueKind == System.Text.Json.JsonValueKind.String) used.Add(anyFont.GetString()!);
                if (node.TryGetProperty("type", out _) && node.TryGetProperty("fontFamily", out var font) &&
                    !(node.TryGetProperty("data", out var data) && data.ValueKind == System.Text.Json.JsonValueKind.Object && data.TryGetProperty("textLayout", out _)))
                    fonts.Add(font.GetString()!);
                foreach (var child in node.EnumerateObject()) RequiredFonts(child.Value);
            }
            RequiredFonts(input.Design);
            if (OficioDesignValidation.IsOficio(input.Design))
                fonts.Add(input.Design.GetProperty("oficio").GetProperty("fontFamily").GetString()!);
            var page = await PageAsync(context, timeout.Token, [.. fonts], [.. used]);
            var payload = System.Text.Json.JsonSerializer.Serialize(new {
                folio = input.Folio, urlValidacion = input.ValidationUrl, anchoPt = input.Width, altoPt = input.Height, disenoResuelto = input.Design
            });
            // JSON es argumento de datos, nunca se interpola en código ni HTML.
            var oficio = OficioDesignValidation.IsOficio(input.Design);
            byte[] bytes;
            if (oficio)
            {
                var layout = await page.EvaluateAsync<JsonElement>("""
                    async json => {
                        try { return { Pages: await window.OficioLayout.render(JSON.parse(json), document.body), Error: null }; }
                        catch (e) {
                            const safe = ["El oficio supera 60 páginas.", "Membrete, pie y márgenes no dejan espacio suficiente para el cuerpo.",
                              "El campo documental excede una página.", "No hay espacio para una línea de texto.", "No hay espacio para el texto.",
                              "No fue posible paginar el párrafo sin recortarlo.", "El bloque de cierre/firma excede una página. Reduce sus dimensiones."];
                            if (safe.includes(e.message)) return { Pages: 0, Error: e.message };
                            throw e;
                        }
                    }
                    """, payload).WaitAsync(timeout.Token);
                var layoutError = layout.GetProperty("Error");
                if (layoutError.ValueKind == JsonValueKind.String)
                    throw PlantillasApiException.BadRequest(layoutError.GetString()!);
                var pages = layout.GetProperty("Pages").GetInt32();
                if (pages is < 1 or > OficioDesignValidation.MaxPages) throw PlantillasApiException.BadRequest("El oficio supera el límite de páginas.");
                var printing = page.PdfAsync(new() { Width = (input.Width / 72).ToString(System.Globalization.CultureInfo.InvariantCulture) + "in",
                    Height = (input.Height / 72).ToString(System.Globalization.CultureInfo.InvariantCulture) + "in", PrintBackground = true,
                    PreferCSSPageSize = true, Margin = new() { Top = "0", Bottom = "0", Left = "0", Right = "0" } });
                bytes = await printing.WaitAsync(timeout.Token);
                Services.Documentos.PdfEnvelopeValidator.Validate(bytes, input.Width, input.Height, pages);
                using var pdfStream = new MemoryStream(bytes, false);
                using var pdf = PdfSharp.Pdf.IO.PdfReader.Open(pdfStream, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
                if (pdf.PageCount != pages) throw PlantillasApiException.BadRequest("El PDF no coincide con la paginación calculada.");
            }
            else
            {
                var base64 = await page.EvaluateAsync<string>("async json => window.DocumentoRenderer.renderPdf(JSON.parse(json))", payload).WaitAsync(timeout.Token);
                bytes = Convert.FromBase64String(base64);
                Services.Documentos.PdfEnvelopeValidator.Validate(bytes, input.Width, input.Height);
            }
            var ticks = Stopwatch.GetTimestamp() - started;
            Interlocked.Add(ref totalTicks, ticks); UpdateMax(ref maximumTicks, ticks); Interlocked.Increment(ref completed);
            available = true;
            logger.LogInformation("Render success operation {Operation} elapsedMs {ElapsedMs} correlation {CorrelationId}", input.Operation, Stopwatch.GetElapsedTime(started).TotalMilliseconds, correlation);
            return new(bytes, oficio ? "Chromium/OficioDOM" : Engine, version, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
        catch (Exception e) when (e is PlaywrightException or OperationCanceledException or System.TimeoutException or FormatException or PlantillasApiException)
        {
            Interlocked.Increment(ref failed);
            if (e is not PlantillasApiException) available = false;
            logger.LogWarning("Render failed operation {Operation} type {ErrorType} elapsedMs {ElapsedMs} correlation {CorrelationId}", input.Operation, e.GetType().Name, Stopwatch.GetElapsedTime(started).TotalMilliseconds, correlation);
            if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
            if (e is PlantillasApiException) throw;
            if (e is OperationCanceledException or System.TimeoutException)
                throw new PlantillasApiException(504, "Render excedido", "El render excedió el tiempo permitido. No se confirmó la emisión; reintenta la misma preparación.");
            throw Unavailable("El renderer no está disponible. No se confirmó la emisión; reintenta la misma preparación.");
        }
        finally
        {
            if (context is not null) try { await context.CloseAsync().WaitAsync(TimeSpan.FromSeconds(5)); } catch (Exception e) when (e is PlaywrightException or System.TimeoutException) { available = false; }
            Interlocked.Decrement(ref active); slots.Release();
        }
    }

    public async Task<RendererStatus> CheckAsync(CancellationToken ct)
    {
        // Cache de 30 s: inicia/contextualiza y dibuja un píxel, no genera un PDF por consulta.
        if (checkedAt < DateTime.UtcNow.AddSeconds(-30) && await health.WaitAsync(0, ct))
        {
            try
            {
                // El probe respeta la misma capacidad; bajo carga no crea un contexto adicional.
                if (await slots.WaitAsync(0, ct))
                {
                    try
                    {
                        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
                        var engine = await BrowserAsync(timeout.Token);
                        var context = await ContextAsync(engine, timeout.Token);
                        try {
                            // Readiness comprueba el motor; fuentes históricas se verifican por documento.
                            // No declarar el motor caído cuando un texto opt-in puede usar su fallback explícito.
                            var page = await PageAsync(context, timeout.Token, []);
                            available = await page.EvaluateAsync<bool>("()=>{ if(typeof window.OficioLayout?.render!=='function')return false; const c=new fabric.StaticCanvas(document.createElement('canvas'),{width:1,height:1}); c.renderAll(); const result=c.toDataURL().startsWith('data:image/png'); c.dispose(); return result; }").WaitAsync(timeout.Token);
                        } finally { await context.CloseAsync().WaitAsync(TimeSpan.FromSeconds(5)); }
                    }
                    finally { slots.Release(); }
                }
                checkedAt = DateTime.UtcNow;
            }
            catch (Exception e) when (e is PlaywrightException or OperationCanceledException or System.TimeoutException or PlantillasApiException)
            { available = false; checkedAt = DateTime.UtcNow; logger.LogWarning("Renderer readiness unavailable {ErrorType} correlation {CorrelationId}", e.GetType().Name, accessor.HttpContext?.TraceIdentifier); }
            finally { health.Release(); }
        }
        var done = Interlocked.Read(ref completed);
        return new(Engine, version, available && browser?.IsConnected == true, active, waiting, options.MaxConcurrency, done, Interlocked.Read(ref failed),
            done == 0 ? 0 : Interlocked.Read(ref totalTicks) * 1000d / Stopwatch.Frequency / done, Interlocked.Read(ref maximumTicks) * 1000d / Stopwatch.Frequency, peak);
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        do { await CheckAsync(ct); } while (await timer.WaitForNextTickAsync(ct));
    }
    public override async Task StopAsync(CancellationToken ct)
    {
        await base.StopAsync(ct);
        if (browser is not null) try { await browser.CloseAsync(); } catch (PlaywrightException) { }
        playwright?.Dispose();
    }
    private static PlantillasApiException Unavailable(string message) => new(503, "Renderer no disponible", message);
    // Playwright no cancela todos los comandos del protocolo: cerrar resultados tardíos.
    private static async Task CloseLateBrowserAsync(Task<IBrowser> pending)
    {
        try { var value = await pending; await value.CloseAsync().WaitAsync(TimeSpan.FromSeconds(5)); }
        catch (Exception e) when (e is PlaywrightException or System.TimeoutException or OperationCanceledException) { }
    }
    private static async Task CloseLateContextAsync(Task<IBrowserContext> pending)
    {
        try { var value = await pending; await value.CloseAsync().WaitAsync(TimeSpan.FromSeconds(5)); }
        catch (Exception e) when (e is PlaywrightException or System.TimeoutException or OperationCanceledException) { }
    }
    private static void UpdateMax(ref long field, long value) { long old; do { old = Interlocked.Read(ref field); if (old >= value) return; } while (Interlocked.CompareExchange(ref field, value, old) != old); }
    private static void UpdateMax(ref int field, int value) { int old; do { old = Volatile.Read(ref field); if (old >= value) return; } while (Interlocked.CompareExchange(ref field, value, old) != old); }
}
