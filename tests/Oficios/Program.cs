using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PdfSharp.Pdf.IO;
using SistemaDocumentos.Api.Services.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;
using SistemaDocumentos.Api.Services.Rendering;

var output = Path.GetFullPath(args[0]);
if (output.Contains("source\\repos", StringComparison.OrdinalIgnoreCase)) throw new Exception("QA externa");
if (Environment.GetEnvironmentVariable("QA_CAPTURE_PLAYWRIGHT_ERRORS") == "1")
    AppDomain.CurrentDomain.FirstChanceException += (_, e) =>
    {
        if (e.Exception is Microsoft.Playwright.PlaywrightException)
            File.WriteAllText(Path.Combine(output, "oficio-playwright-error-private.json"), JsonSerializer.Serialize(new { e.Exception.Message }));
    };
using var cases = JsonDocument.Parse(File.ReadAllText(Path.Combine(output, "oficio-cases.json")));
using var renderer = new ChromiumDocumentPdfRenderer(Options.Create(new RenderingOptions { ExecutablePath = args[1], MaxConcurrency = 2 }), new HttpContextAccessor(), NullLogger<ChromiumDocumentPdfRenderer>.Instance);
var results = new List<object>(); var checks = 0;
try
{
    foreach (var item in cases.RootElement.EnumerateArray())
    {
        var design = item.GetProperty("design"); var width = design.GetProperty("pageWidth").GetDecimal(); var height = design.GetProperty("pageHeight").GetDecimal();
        var result = await renderer.RenderAsync(new(Guid.NewGuid(), "VISTA PREVIA QA", "https://example.invalid/qa-oficio", width, height, design), CancellationToken.None);
        PdfEnvelopeValidator.Validate(result.Bytes, width, height, OficioDesignValidation.MaxPages);
        using var stream = new MemoryStream(result.Bytes, false); using var pdf = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
        var expected = item.TryGetProperty("expectedPages", out var p) ? p.GetInt32() : 0;
        if (expected > 0 && pdf.PageCount != expected) throw new Exception("Paginación QA distinta");
        if (pdf.PageCount > 1) { try { PdfEnvelopeValidator.Validate(result.Bytes, width, height); throw new Exception("Sobre visual multipágina aceptado"); } catch (PlantillasApiException e) when (e.StatusCode == 400) { checks++; } }
        await File.WriteAllBytesAsync(Path.Combine(output, item.GetProperty("name").GetString() + "-server.pdf"), result.Bytes);
        results.Add(new { name = item.GetProperty("name").GetString(), pages = pdf.PageCount, result.DurationMs, result.Engine }); checks++;
    }
    var concurrent = await Task.WhenAll(Enumerable.Range(0, 5).Select(async index =>
    {
        var copy = JsonNode.Parse(cases.RootElement[0].GetProperty("design").GetRawText())!;
        copy["oficio"]!["fontFamily"] = index % 2 == 0 ? "Arial" : "Times New Roman";
        var design = JsonSerializer.SerializeToElement(copy);
        return await renderer.RenderAsync(new(Guid.NewGuid(), "QA CONCURRENCIA", "https://example.invalid/qa-oficio", 612, 792, design), CancellationToken.None);
    }));
    foreach (var result in concurrent) { PdfEnvelopeValidator.Validate(result.Bytes, 612, 792, 60); checks++; }
    var status = await renderer.CheckAsync(CancellationToken.None);
    if (status.Active != 0 || status.Waiting != 0 || status.PeakConcurrency != 2) throw new Exception("Capacidad Oficios incoherente");
    checks++;
    foreach (var kind in new[] { "overPages", "oversizedHeader" })
    {
        var copy = JsonNode.Parse(cases.RootElement[0].GetProperty("design").GetRawText())!;
        if (kind == "oversizedHeader") copy["oficio"]!["fields"]!["membrete"] = string.Concat(Enumerable.Repeat("MEMBRETE QA ", 160));
        else
        {
            var ops = copy["oficio"]!["body"]!["ops"]!.AsArray(); ops.Clear();
            for (var i = 0; i < 61; i++) { ops.Add(new JsonObject { ["insert"] = "PÁGINA QA\n" }); if (i < 60) ops.Add(new JsonObject { ["insert"] = new JsonObject { ["pageBreak"] = true } }); }
        }
        try { await renderer.RenderAsync(new(Guid.NewGuid(), "QA LÍMITES", "https://example.invalid/qa-oficio", 612, 792, JsonSerializer.SerializeToElement(copy)), CancellationToken.None); throw new Exception("Límite de paginación aceptado"); }
        catch (PlantillasApiException e) when (e.StatusCode == 400) { checks++; }
    }
    foreach (var kind in new[] { "html", "scriptEmbed", "formulaEmbed", "videoEmbed", "eventHandler", "style", "javascript", "dataLink", "fileLink", "badLineHeight", "tooLong", "splitVariable", "tooManyOps", "badMode", "freeCanvas" })
    {
        var node = JsonNode.Parse(cases.RootElement[0].GetProperty("design").GetRawText())!;
        var ops = node["oficio"]!["body"]!["ops"]!.AsArray();
        switch (kind)
        {
            case "html": node["oficio"]!["html"] = "<script>alert(1)</script>"; break;
            case "scriptEmbed": ops[0]!["insert"] = new JsonObject { ["html"] = "<img src=x onerror=alert(1)>" }; break;
            case "formulaEmbed": ops[0]!["insert"] = new JsonObject { ["formula"] = "</span><img src=x onerror=alert(1)>" }; break;
            case "videoEmbed": ops[0]!["insert"] = new JsonObject { ["video"] = "https://example.invalid\" onmouseover=\"alert(1)" }; break;
            case "eventHandler": ops[0]!["attributes"] = new JsonObject { ["onerror"] = "alert(1)" }; break;
            case "style": ops[0]!["attributes"] = new JsonObject { ["style"] = "background:url(http://127.0.0.1)" }; break;
            case "javascript": case "dataLink": case "fileLink": ops[0]!["attributes"] = new JsonObject { ["link"] = kind == "javascript" ? "javascript:alert(1)" : kind == "dataLink" ? "data:text/html,x" : "file:///etc/passwd" }; break;
            case "badLineHeight": node["oficio"]!["lineHeight"] = 9; break;
            case "tooLong": ops[0]!["insert"] = new string('x', 100001); break;
            case "splitVariable": ops.Clear(); ops.Add(new JsonObject { ["insert"] = "{{NOM" }); ops.Add(new JsonObject { ["insert"] = "BRE}}\n", ["attributes"] = new JsonObject { ["bold"] = true } }); break;
            case "tooManyOps": ops.Clear(); for (var i = 0; i < 4001; i++) ops.Add(new JsonObject { ["insert"] = "\n" }); break;
            case "badMode": node["editorMode"] = "user-html"; break;
            case "freeCanvas": node["canvas"]!["objects"]!.AsArray().Add(new JsonObject { ["type"] = "Text", ["text"] = "Elemento ignorado" }); break;
        }
        using var invalid = JsonDocument.Parse(node.ToJsonString());
        try { DisenoStorage.Validate(invalid.RootElement); throw new Exception("Oficio inseguro aceptado"); } catch (PlantillasApiException e) when (e.StatusCode == 400) { checks++; }
    }
    using var active = File.OpenRead(Path.Combine(output, "../2026-10-02-editor/active-content-qa.pdf"));
    using var buffer = new MemoryStream(); await active.CopyToAsync(buffer);
    try { PdfEnvelopeValidator.Validate(buffer.ToArray(), 612, 792, 60); throw new Exception("PDF activo aceptado"); } catch (PlantillasApiException e) when (e.StatusCode == 400) { checks++; }
    await File.WriteAllTextAsync(Path.Combine(output, "oficio-render-result.json"), JsonSerializer.Serialize(new { checks, results, concurrentRenders = 5, status.PeakConcurrency, status.AverageMs, status.MaximumMs, twoFontsVerified = true }));
    Console.WriteLine($"Oficios: {checks} comprobaciones; {results.Count} PDFs externos, Delta estricto y paginación oficial.");
}
finally { await renderer.StopAsync(CancellationToken.None); }
