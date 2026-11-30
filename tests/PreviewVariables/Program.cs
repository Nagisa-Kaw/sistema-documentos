global using Microsoft.AspNetCore.Http;
using System.Security.Cryptography;
using System.Text.Json;
using SistemaDocumentos.Api.Services.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;

var checks = 0;
void Check(bool value, string message)
{
    if (!value) throw new Exception(message);
    checks++;
}
void Reject(Action action, params string[] expectedKeys)
{
    try { action(); throw new Exception("Se aceptó un diseño con variables pendientes."); }
    catch (PlantillasApiException e)
    {
        Check(e.StatusCode == 400, "El rechazo debe ser una validación de entrada.");
        foreach (var key in expectedKeys) Check(e.Message.Contains(key, StringComparison.Ordinal), "No se explicó el faltante " + key);
        Check(e.Message.Contains("nueva versión", StringComparison.Ordinal), "Debe indicar una reparación sin alterar la versión publicada.");
    }
}
string[] automatic = ["FOLIO", "NUMERO_DOCUMENTO", "QR", "INSTITUCION", "SIGLAS_INSTITUCION", "TIPO_DOCUMENTO"];
using var missing = JsonDocument.Parse("""
{"canvas":{"objects":[{"type":"Textbox","text":"{{NOMBRE}}: {{OFICIO_NO}}", "data":{"textLayout":{"sourceText":"{{CARRERA}} / {{ oficio_no }}"}}}]}}
""");
Check(DocumentDesignVariables.RequiredKeys(missing.RootElement).SequenceEqual(new[] { "CARRERA", "NOMBRE", "OFICIO_NO" }), "Debe detectar y deduplicar texto visible y sourceText.");
Reject(() => DocumentDesignVariables.RequireAssociated(missing.RootElement, ["NOMBRE"], automatic), "CARRERA", "OFICIO_NO");
DocumentDesignVariables.RequireAssociated(missing.RootElement, ["nombre", "carrera", "oficio_no"], automatic); checks++;
using var nested = JsonDocument.Parse("""
{"canvas":{"objects":[{"type":"Group","objects":[{"type":"Textbox","text":"{{MATRICULA}}"}]}]},"oficio":{"fields":{"numero":"{{NUMERO_DOCUMENTO}}"}}}
""");
Reject(() => DocumentDesignVariables.RequireAssociated(nested.RootElement, [], automatic), "MATRICULA");
DocumentDesignVariables.RequireAssociated(nested.RootElement, ["MATRICULA"], automatic); checks++;
using var auto = JsonDocument.Parse(JsonSerializer.Serialize(new { text = string.Join(" / ", automatic.Select(k => "{{" + k + "}}")) }));
DocumentDesignVariables.RequireAssociated(auto.RootElement, [], automatic); checks++;
using var literal = JsonDocument.Parse("""{"text":"Texto sin variables: {NOMBRE}, 70 %, Ñ"} """);
Check(DocumentDesignVariables.RequiredKeys(literal.RootElement).Count == 0, "No convertir texto literal en variables.");
using var escaped = JsonDocument.Parse("""{"text":"\u007b\u007bOFICIO_NO\u007d\u007d"}""");
Reject(() => DocumentDesignVariables.RequireAssociated(escaped.RootElement, [], automatic), "OFICIO_NO");

var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    ["NOMBRE"] = "ESTUDIANTE FICTICIO", ["CARRERA"] = "CARRERA DEMO", ["OFICIO_NO"] = "OFICIO-DEMO-017"
};
var resolver = new DocumentoDesignResolver();
var resolved = resolver.Resolve(missing.RootElement, values, "https://example.invalid/preview-sin-emision");
Check(!resolved.GetRawText().Contains("{{"), "La resolución completa no debe dejar marcadores.");
Check(missing.RootElement.GetProperty("canvas").GetProperty("objects")[0].GetProperty("text").GetString()!.Contains("{{OFICIO_NO}}"), "El snapshot fuente debe permanecer intacto.");
try { resolver.Resolve(missing.RootElement, new Dictionary<string, string>(), "https://example.invalid/preview"); throw new Exception("Se inventaron valores."); }
catch (PlantillasApiException e) { Check(e.StatusCode == 400, "El resolver estricto debe seguir rechazando valores faltantes."); }
using var numbers = JsonDocument.Parse("""{"text":"{{OFICIO_NO}} / {{NUMERO_DOCUMENTO}} / {{FOLIO}}"}""");
values["NUMERO_DOCUMENTO"] = "VISTA PREVIA"; values["FOLIO"] = "VISTA PREVIA";
Check(resolver.Resolve(numbers.RootElement, values, "https://example.invalid/preview").GetProperty("text").GetString() == "OFICIO-DEMO-017 / VISTA PREVIA / VISTA PREVIA", "Oficio administrativo y folio deben mantenerse distintos.");

if (args.Length == 3)
{
    // Optional regression uses exported snapshots only; no DB, HTTP, renderer or emission.
    var before = SHA256.HashData(File.ReadAllBytes(args[0]));
    using var actual = JsonDocument.Parse(File.ReadAllText(args[0]));
    using var qaReport = JsonDocument.Parse(File.ReadAllText(args[1]));
    var required = DocumentDesignVariables.RequiredKeys(actual.RootElement);
    string[] original = ["NOMBRE", "FOLIO", "NUMERO_DOCUMENTO", "QR"];
    var expectedMissing = new[] { "CARRERA", "CIUDAD", "CLAVE_INSTITUCIONAL", "ESTADO_ACADEMICO", "FECHA_EXPEDICION", "MATRICULA", "NSS", "OFICIO_NO", "PERIODO_FIN", "PERIODO_INICIO", "PORCENTAJE_CREDITOS", "SEMESTRE", "VACACIONES_FIN", "VACACIONES_INICIO" };
    var actualMissing = required.Except(original.Concat(automatic), StringComparer.OrdinalIgnoreCase).ToArray();
    Check(actualMissing.SequenceEqual(expectedMissing), "La regresión debe reproducir los 14 faltantes del diseño exportado.");
    Reject(() => DocumentDesignVariables.RequireAssociated(actual.RootElement, original, automatic), expectedMissing);
    var qaBindings = qaReport.RootElement.GetProperty("variables").EnumerateArray().Select(v => v.GetProperty("clave").GetString()!).ToArray();
    DocumentDesignVariables.RequireAssociated(actual.RootElement, qaBindings, automatic); checks++;
    var sampleValues = required.ToDictionary(k => k, k => "DEMOSTRACIÓN " + k, StringComparer.OrdinalIgnoreCase);
    sampleValues["FOLIO"] = "VISTA PREVIA"; sampleValues["NUMERO_DOCUMENTO"] = "VISTA PREVIA";
    sampleValues["QR"] = "https://example.invalid/preview-sin-emision";
    var sample = resolver.Resolve(actual.RootElement, sampleValues, sampleValues["QR"]);
    Check(DocumentDesignVariables.RequiredKeys(sample).Count == 0, "Con asociaciones completas y valores explícitos se resuelve la muestra.");
    Check(SHA256.HashData(File.ReadAllBytes(args[0])).SequenceEqual(before), "No modificar el exportado de referencia.");
    File.WriteAllText(args[2], JsonSerializer.Serialize(new
    {
        checks, RequiredKeys = required, MissingOriginalBindings = actualMissing,
        CorrectedAssociationKeys = qaBindings, SourceSnapshotSHA256 = Convert.ToHexString(before),
        SnapshotSourceUnchanged = true, DatabaseConnections = 0, HttpRequests = 0, DocumentsGenerated = 0,
        CorrectedAssociationResolutionPassed = true
    }, new JsonSerializerOptions { WriteIndented = true }));
}
using var qrLabel = JsonDocument.Parse("""
{"canvas":{"objects":[{"type":"Group","objects":[{"type":"Textbox","text":"QR DE VISTA PREVIA\nNO EMITIDO","data":{"name":"Advertencia QR","kind":"text","textLayout":{"sourceText":"QR DE VISTA PREVIA\nNO EMITIDO"}}}]}]}}
""");
var issuedLabel = resolver.Resolve(qrLabel.RootElement, values, "https://example.invalid/validacion/qa");
Check(!issuedLabel.GetRawText().Contains("NO EMITIDO"), "La emisión no debe afirmar que su QR es de vista previa.");
Check(issuedLabel.GetProperty("canvas").GetProperty("objects")[0].GetProperty("objects")[0].GetProperty("data").GetProperty("textLayout").GetProperty("sourceText").GetString() == "QR DE VALIDACIÓN", "AutoFit no debe restaurar el rótulo de vista previa al renderizar.");
Check(resolver.Resolve(qrLabel.RootElement, values, "https://example.invalid/preview", preview: true).GetRawText().Contains("NO EMITIDO"), "La vista previa conserva su advertencia.");
Check(qrLabel.RootElement.GetRawText().Contains("NO EMITIDO"), "El recurso original permanece intacto.");
using var ordinaryLabel = JsonDocument.Parse("""{"text":"QR DE VISTA PREVIA NO EMITIDO","data":{"name":"Texto libre"}}""");
Check(resolver.Resolve(ordinaryLabel.RootElement, values, "https://example.invalid/qa").GetRawText().Contains("NO EMITIDO"), "No cambiar textos libres por coincidencia parcial.");
Console.WriteLine($"Variables de vista previa: {checks} comprobaciones correctas; sin BD, HTTP, PDF ni emisiones.");
