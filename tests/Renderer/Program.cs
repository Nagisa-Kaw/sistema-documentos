using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using SistemaDocumentos.Api.Services.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;
using SistemaDocumentos.Api.Services.Rendering;

if (args.Length != 2) throw new ArgumentException("Evidencias externas y ejecutable Chromium administrativo.");
var output = Path.GetFullPath(args[0]); Directory.CreateDirectory(output);
var options = new RenderingOptions { ExecutablePath = args[1], MaxConcurrency = 2 };
JsonElement Design(object[] objects) => JsonSerializer.SerializeToElement(new { pageWidth = 612, pageHeight = 792, canvas = new { objects } });
DocumentRenderInput Input(JsonElement design) => new(Guid.NewGuid(), "QA-RENDER-ONLY", "https://example.invalid/qa", 612, 792, design);
var checks = 0;
void Check(bool condition) { if (!condition) throw new Exception("Assertion failed"); checks++; }
void Reject(JsonElement design) {
    try { RenderDesignGuard.Validate(Input(design), options); throw new Exception("Unsafe JSON accepted"); }
    catch (PlantillasApiException e) { Check(e.StatusCode == 400); }
}
foreach (var src in new[] { "http://127.0.0.1/private", "https://external.test/track", "file:///etc/passwd", "data:image/svg+xml;base64,PHN2Zz4=" }) Reject(Design([new { type = "Image", src }]));
Reject(Design([new { type = "Textbox", fontFamily = "Uninstalled QA font" }]));
Reject(Design([new Dictionary<string, object> { ["type"] = "Rect", ["__proto__"] = new { unsafeValue = true } }]));
Reject(Design([new { type = "UnknownCustomJavaScript" }]));
Reject(Design([new { type = 1 }])); Reject(Design([new { type = "Group", objects = "invalid" }]));
var prepared = new DocumentoPreparation(Guid.NewGuid(), 1, 1, "owner", "QA", "code", "token", "url", DateTime.UtcNow, null, [], DateTime.UtcNow.AddMinutes(5));
var store = new DocumentoPreparationStore(); store.Save(prepared);
try { await store.AcquireAsync(prepared.Id, "other", CancellationToken.None); throw new Exception("Wrong actor"); } catch (PlantillasApiException e) { Check(e.StatusCode == 404); }
var lease = await store.AcquireAsync(prepared.Id, "owner", CancellationToken.None);lease.Gate.Release();
var retry = await store.AcquireAsync(prepared.Id, "owner", CancellationToken.None); Check(ReferenceEquals(lease, retry));retry.DocumentId = 123;retry.Gate.Release();
var replay = await store.AcquireAsync(prepared.Id, "owner", CancellationToken.None);Check(replay.DocumentId == 123);replay.Gate.Release();
using var renderer = new ChromiumDocumentPdfRenderer(Options.Create(options), new HttpContextAccessor(), NullLogger<ChromiumDocumentPdfRenderer>.Instance);
try {
    Check((await renderer.CheckAsync(CancellationToken.None)).Available);
    var input = Input(Design([new { type = "Textbox", left = 40, top = 40, width = 400, text = "QA concurrent renderer", fontFamily = "Arial", fontSize = 20, originX = "left", originY = "top" }]));
    var outputs = await Task.WhenAll(Enumerable.Range(0,10).Select(_ => renderer.RenderAsync(input with { Operation = Guid.NewGuid() }, CancellationToken.None)));
    foreach(var result in outputs) { PdfEnvelopeValidator.Validate(result.Bytes,612,792);Check(result.Bytes.Length > 1000); }
    var status = await renderer.CheckAsync(CancellationToken.None);Check(status.PeakConcurrency == 2);Check(status.Completed == 10 && status.Waiting == 0 && status.Active == 0);
    // Caída del browser del propio harness (no se matan procesos ajenos).
    var field = typeof(ChromiumDocumentPdfRenderer).GetField("browser",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!;
    await ((IBrowser)field.GetValue(renderer)!).CloseAsync();
    Check((await renderer.RenderAsync(input,CancellationToken.None)).Bytes.Length > 1000);
    await File.WriteAllTextAsync(Path.Combine(output,"renderer-unit-result.json"),JsonSerializer.Serialize(new { checks,guardRejected = 9,replay = true,peakConcurrency = status.PeakConcurrency,status.AverageMs,status.MaximumMs,browserRecovered = true }));
    Console.WriteLine(JsonSerializer.Serialize(new { checks, peakConcurrency = status.PeakConcurrency, browserRecovered = true }));
} finally { await renderer.StopAsync(CancellationToken.None); }
// Mismos errores del motor sin emitir datos adicionales en MySQL.
foreach (var fault in new[] { "missing", "timeout", "font" }) {
    var failureOptions = new RenderingOptions { ExecutablePath = fault == "missing" ? Path.Combine(output,"engine-not-installed.exe") : args[1], TimeoutSeconds = fault == "timeout" ? 1 : 30,
        AllowedFonts = fault == "font" ? ["QA uninstalled font"] : ["Arial","Times New Roman"] };
    using var failedRenderer = new ChromiumDocumentPdfRenderer(Options.Create(failureOptions),new HttpContextAccessor(),NullLogger<ChromiumDocumentPdfRenderer>.Instance);
    try {
        var faultDesign = fault == "font" ? Design([new { type = "Textbox", text = "QA missing font", fontFamily = "QA uninstalled font", fontSize = 12, width = 100 }]) : Design([]);
        try { await failedRenderer.RenderAsync(Input(faultDesign),CancellationToken.None);throw new Exception("Expected failure "+fault); }
        catch(PlantillasApiException e) { Check(e.StatusCode == (fault == "missing" ? 503 : fault == "timeout" ? 504 : 409)); }
    } finally { await failedRenderer.StopAsync(CancellationToken.None); }
}
await File.WriteAllTextAsync(Path.Combine(output,"renderer-fault-unit-result.json"),JsonSerializer.Serialize(new { checks,missing = 503,timeout = 504,missingFont = 409 }));
Console.WriteLine(JsonSerializer.Serialize(new { checks,missing = 503,timeout = 504,missingFont = 409 }));
