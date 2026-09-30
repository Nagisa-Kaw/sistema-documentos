using ClosedXML.Excel;
using System.IO.Compression;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Services.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;

var checks = 0;
void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
var publication = new PublicacionGeneracionDto(1, 1, "Prueba", 1, 1, "Constancia", 612, 792,
    [new(1, "NOMBRE", "Texto", null, true, null, false), new(2, "FECHA", "Fecha", null, true, null, false),
     new(3, "HORAS", "Numero", null, false, null, false), new(4, "APROBADO", "Booleano", null, false, null, false),
     new(5, "QR", "Qr", null, true, null, true)]);
var mapping = new Dictionary<string, int?> { ["NOMBRE"] = 0, ["FECHA"] = 1, ["HORAS"] = 2, ["APROBADO"] = 3 };
ExcelFila Row(int n, params string[] values) => new(n, values.Select(x => new ExcelCelda(x)).ToArray());
var sheet = new ExcelHoja("Datos", ["Alumno", "FechaCurso", "Horas", "Aprobado"],
    [Row(2, "Ana", "2026-09-18", "4.5", "sí"), Row(3, "", "2026-09-18", "5", "true"),
     Row(4, "Pedro", "fecha mala", "5", "false"), Row(5, "", "", "", ""),
     Row(6, "Luis", "2026-09-18", "abc", "quizás")]);
var preview = LoteValidator.Preview(sheet, publication, mapping);
Check(preview.Validas == 1 && preview.Invalidas == 4, "Conteo de validación incorrecto");
Check(preview.Filas[0].Valores["APROBADO"] == "true", "Booleano español");
Check(preview.Filas[1].Errores.Any(x => x.Variable == "NOMBRE" && x.Columna == "Alumno" && x.Fila == 3), "Error obligatorio no localizado");
Check(preview.Filas[2].Errores.Any(x => x.Variable == "FECHA"), "Fecha inválida aceptada");
Check(preview.Filas[3].Errores.Any(x => x.Motivo.Contains("vacía")), "Fila vacía aceptada");
Check(preview.Filas[4].Errores.Count == 2, "Número/booleano inválidos aceptados");
Check(LoteValidator.NormalizeHeader("  Nú_me-ro ") == "NUMERO", "Normalización de encabezados");
try { LoteValidator.Preview(sheet, publication, new() { ["QR"] = 0 }); throw new Exception("Se aceptó QR manual"); }
catch (PlantillasApiException) { checks++; }
try { LoteValidator.Preview(sheet, publication, new() { ["NOMBRE"] = 99 }); throw new Exception("Se aceptó columna fuera de rango"); }
catch (PlantillasApiException) { checks++; }
using (var workbook = new XLWorkbook())
{
    var ws = workbook.AddWorksheet("Datos");
    ws.Cell(1, 1).Value = "Nombre"; ws.Cell(1, 2).Value = "Fecha";
    ws.Cell(2, 1).Value = "Ana"; ws.Cell(2, 2).Value = new DateTime(2026, 9, 18);
    ws.Cell(4, 1).Value = "Luis"; ws.Cell(4, 2).FormulaA1 = "TODAY()";
    using var stream = new MemoryStream(); workbook.SaveAs(stream); stream.Position = 0;
    var read = ExcelImportStore.Read(stream);
    Check(read[0].Filas.Count == 3, "No conserva huecos entre filas");
    Check(read[0].Filas[0].Celdas[1].Valor == "2026-09-18", "Fecha Excel tipada");
    Check(read[0].Filas[2].Celdas[1].Error is not null, "Fórmula no bloqueada");
    ws.Cell(ExcelImportStore.MaxRows + 2, 1).Value = "Fuera del límite";
    using var large = new MemoryStream(); workbook.SaveAs(large); large.Position = 0;
    try { ExcelImportStore.Read(large); throw new Exception("Se aceptaron más filas que el límite configurado"); }
    catch (PlantillasApiException) { checks++; }
}
// Paquete OOXML real sin hojas: rechazo controlado, no simulación por extensión.
using (var empty = new MemoryStream())
{
    using (var zip = new ZipArchive(empty, ZipArchiveMode.Create, leaveOpen: true))
    {
        foreach (var pair in new Dictionary<string, string>
        {
            ["[Content_Types].xml"] = "<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'><Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/><Override PartName='/xl/workbook.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml'/></Types>",
            ["_rels/.rels"] = "<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'><Relationship Id='rId1' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument' Target='xl/workbook.xml'/></Relationships>",
            ["xl/workbook.xml"] = "<workbook xmlns='http://schemas.openxmlformats.org/spreadsheetml/2006/main'><sheets/></workbook>"
        })
        {
            using var writer = new StreamWriter(zip.CreateEntry(pair.Key).Open()); writer.Write(pair.Value);
        }
    }
    empty.Position = 0;
    try { ExcelImportStore.Read(empty); throw new Exception("Se aceptó workbook sin hojas"); }
    catch (PlantillasApiException) { checks++; }
}
Console.WriteLine($"Excel y validación: {checks} comprobaciones correctas; sin modificar MySQL.");
if (args.Length == 2 && args[0] == "--fixtures")
{
    var output = Path.GetFullPath(args[1]);
    Directory.CreateDirectory(output);
    foreach (var count in new[] { 5, 25, 100 })
    {
        using var workbook = new XLWorkbook(); var ws = workbook.AddWorksheet("Participantes");
        ws.Cell(1, 1).Value = "Nómbre"; ws.Cell(1, 2).Value = "Fecha";
        var names = new[] { "Ana López", "Luis García", "Pedro Martínez", "María Torres", "Diego Hernández" };
        for (var i = 0; i < count; i++) { ws.Cell(i + 2, 1).Value = count == 5 ? names[i] + " (QA Excel)" : $"QA Excel {count} - {i + 1:000}"; ws.Cell(i + 2, 2).Value = new DateTime(2026, 9, 18); }
        ws.Column(1).Width = 34; ws.Column(2).Width = 16; ws.Column(2).Style.DateFormat.Format = "yyyy-mm-dd";
        ws.Range("A1:B1").Style.Font.Bold = true;
        workbook.SaveAs(Path.Combine(output, $"lote-{count}.xlsx"));
    }
    using var errors = new XLWorkbook(); var es = errors.AddWorksheet("Errores");
    es.Cell(1, 1).Value = "Alumno"; es.Cell(1, 2).Value = "FechaCurso";
    es.Cell(2, 1).Value = "QA Excel válida"; es.Cell(2, 2).Value = "2026-09-18";
    es.Cell(3, 2).Value = "2026-09-18";
    // Fila 4 completamente vacía, entre datos: debe detectarse y no emitirse.
    es.Cell(5, 1).Value = "QA fecha inválida"; es.Cell(5, 2).Value = "esto-no-es-fecha";
    errors.AddWorksheet("Otra hoja").Cell(1, 1).Value = "Encabezado";
    es.Column(1).Width = 34; es.Column(2).Width = 24;
    errors.SaveAs(Path.Combine(output, "lote-errores.xlsx"));
    Console.WriteLine($"Fixtures de integración fuera del repositorio: {output}");
}
