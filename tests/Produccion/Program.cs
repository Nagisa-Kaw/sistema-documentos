using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using SistemaDocumentos.Api.Operations;
using SistemaDocumentos.Api.Services.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;
using SistemaDocumentos.Hosting;

if (args.Length != 1) throw new ArgumentException("Proporcionar carpeta externa de evidencias.");
var output = Path.GetFullPath(args[0]);
var pdf = File.ReadAllBytes(Path.Combine(output, "documento-produccion-qa.pdf"));
var checks = 0;
void Check(bool condition) { if (!condition) throw new Exception("Comprobación fallida"); checks++; }
void Invalid(byte[] bytes, decimal w = 612, decimal h = 792)
{
    try { PdfEnvelopeValidator.Validate(bytes, w, h); throw new Exception("Se aceptó PDF inválido"); }
    catch (PlantillasApiException e) { Check(e.StatusCode == 400); }
}
PdfEnvelopeValidator.Validate(pdf, 612, 792); checks++;
Invalid([]); Invalid("%PDF-1.3\nnot a document"u8.ToArray()); Invalid(pdf[..^30]); Invalid(pdf, 500, 500);
var altered = (byte[])pdf.Clone();
var stream = Encoding.Latin1.GetString(pdf).IndexOf("stream\n", StringComparison.Ordinal);
Check(stream > 0); altered[stream + 10] ^= 1;
PdfEnvelopeValidator.Validate(altered, 612, 792); checks++;
// El sobre puede aceptar una alteración de contenido: evidencia explícita de la limitación, no guardar en BD.
Check(!pdf.SequenceEqual(altered));
Check(HostingSetup.ValidOrigin("https://documentos.example.org", true));
Check(HostingSetup.ValidOrigin("https://localhost:7118", true)); // Solo si el operador lo configura explícitamente para una prueba TLS local.
foreach (var url in new[] { "", "http://documentos.example.org", "http://localhost", "https://documentos.example.org/path", "https://user:pass@documentos.example.org", "https://documentos.example.org?q=x", "https://*.example.org" }) Check(!HostingSetup.ValidOrigin(url, true));
var directory = Path.Combine(output, "unit-storage"); Directory.CreateDirectory(directory);
var env = new TestEnvironment { ContentRootPath = output };
var storage = new ResourceStorage(env, Options.Create(new StorageOptions { RootPath = directory }));
Check(storage.Resolve("documentos/test.pdf").StartsWith(directory, StringComparison.OrdinalIgnoreCase));
foreach (var uri in new[] { "../outside", "documentos/../../outside", "C:/Windows/file", "documentos\\file", "/etc/file", "documentos//file" })
{
    try { storage.Resolve(uri); throw new Exception("Traversal aceptado"); } catch (PlantillasApiException e) { Check(e.StatusCode == 400); }
}
var prepared = new DocumentoPreparation(Guid.NewGuid(),1,1,"owner","folio","code","token","url",DateTime.UtcNow,null,[],DateTime.UtcNow.AddMinutes(1));
var store = new DocumentoPreparationStore(); store.Save(prepared);
try { store.Take(prepared.Id,"another"); throw new Exception("Otro actor consumió preparación"); } catch (PlantillasApiException e) { Check(e.StatusCode == 404); }
Check(store.Take(prepared.Id,"owner").Id == prepared.Id);
try { store.Take(prepared.Id,"owner"); throw new Exception("Consumo duplicado"); } catch (PlantillasApiException e) { Check(e.StatusCode == 404); }
store.Save(prepared with { Id = Guid.NewGuid(), ExpiraEn = DateTime.UtcNow.AddSeconds(-1) });
Check(!HostingSetup.IsWithin(Path.Combine(output,"sibling"),directory));
var designs = new DisenoStorage(storage, Options.Create(new PlantillasOptions()));
System.Text.Json.JsonElement Design(string src) => System.Text.Json.JsonSerializer.SerializeToElement(new { pageWidth=612,pageHeight=792,canvas=new { objects=new[] { new { type="Image",src } } } });
foreach (var src in new[] { "https://external.test/image.png", "data:image/svg+xml;base64,PHN2Zz4=", "data:image/png;base64,YWJj", "data:image/png;base64,"+new string('A',4*((UploadOptions.EditorImageBytes+2)/3)+40) })
{
    try { await designs.SaveAsync(1,1,Design(src),CancellationToken.None); throw new Exception("Imagen inválida aceptada"); }
    catch (PlantillasApiException e) { Check(e.StatusCode==400); }
}
Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { checks, pdfTamperedEnvelopeAccepted = true,
    warning = "La validación básica no demuestra correspondencia visual con plantilla; no se guardó el PDF manipulado" }));

sealed class TestEnvironment : IWebHostEnvironment
{
    public string EnvironmentName { get; set; } = "Development";
    public string ApplicationName { get; set; } = "QA";
    public string WebRootPath { get; set; } = "";
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    public string ContentRootPath { get; set; } = "";
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
