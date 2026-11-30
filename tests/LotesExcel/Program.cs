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
// Regresión real: porcentajes formateados, porcentajes de texto y enteros equivalentes.
var credits = new PublicacionGeneracionDto(2, 2, "Créditos QA", 2, 1, "Constancia QA", 612, 792,
    [new(1, "PORCENTAJE_CREDITOS", "Numero", null, true, null, false), new(2, "FECHA", "Fecha", null, true, null, false)]);
using (var workbook = new XLWorkbook())
{
    var ws = workbook.AddWorksheet("Créditos"); ws.Cell(1, 1).Value = "Créditos"; ws.Cell(1, 2).Value = "Fecha";
    ws.Cell(2, 1).Value = .7; ws.Cell(2, 1).Style.NumberFormat.Format = "0%";
    ws.Cell(3, 1).Value = "70%"; ws.Cell(4, 1).Value = 70;
    ws.Cell(5, 1).Value = .705; ws.Cell(5, 1).Style.NumberFormat.Format = "0%";
    ws.Cell(6, 1).Value = "100%"; ws.Cell(7, 1).Value = "101%"; ws.Cell(8, 1).Value = "-1%";
    ws.Cell(9, 1).Value = 70; ws.Cell(9, 1).Style.NumberFormat.Format = "0\\%";
    ws.Cell(10, 1).Value = 70; ws.Cell(10, 1).Style.NumberFormat.Format = "0\"%\"";
    ws.Cell(11, 1).Value = .7; ws.Cell(11, 1).Style.NumberFormat.NumberFormatId = 9;
    for (var r = 2; r <= 11; r++) ws.Cell(r, 2).Value = "05/10/2026";
    using var stream = new MemoryStream(); workbook.SaveAs(stream); stream.Position = 0;
    var read = ExcelImportStore.Read(stream)[0];
    var mapped = LoteValidator.Preview(read, credits, new() { ["PORCENTAJE_CREDITOS"] = 0, ["FECHA"] = 1 });
    foreach (var row in mapped.Filas.Where(x => x.Fila is 2 or 3 or 4 or 9 or 10 or 11))
        Check(row.Errores.Count == 0 && row.Valores["PORCENTAJE_CREDITOS"] == "70", "70%, 70 y formato Excel deben coincidir sin fracciones ni errores binarios.");
    Check(mapped.Filas[3].Valores["PORCENTAJE_CREDITOS"] == "70.5", "No redondear el valor por el formato visual 0%.");
    Check(mapped.Filas[4].Valores["PORCENTAJE_CREDITOS"] == "100", "Aceptar límite 100%.");
    Check(mapped.Filas[5].Errores.Count == 1 && mapped.Filas[6].Errores.Count == 1, "Rechazar créditos fuera de 0 a 100.");
    Check(mapped.Filas.All(x => x.Valores["FECHA"] == "2026-10-05"), "El texto 05/10/2026 debe ser 5 de octubre, sin inversión mes/día.");
}
var rejectedPercent = LoteValidator.Preview(new ExcelHoja("Datos", ["Alumno", "FechaCurso", "Horas", "Aprobado"], [Row(2, "QA", "2026-10-05", "70%", "sí")]), publication, mapping);
Check(rejectedPercent.Invalidas == 1 && rejectedPercent.Filas[0].Errores[0].Variable == "HORAS", "El sufijo % no se permite automáticamente en otras variables numéricas.");
var ambiguousCredits = LoteValidator.Preview(new ExcelHoja("Datos", ["Créditos", "Fecha"], [Row(2, "7,0%", "2026-10-05")]), credits,
    new() { ["PORCENTAJE_CREDITOS"] = 0, ["FECHA"] = 1 });
Check(ambiguousCredits.Invalidas == 1, "No reinterpretar una coma decimal ambigua como separador de miles: 7,0% no debe convertirse en 70.");
// BIFF real: el resultado almacenado de una fórmula no puede pasar como valor fijo.
var biffValues = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "values.xls"));
var biffFormula = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "formula-cached.xls"));
using (var input = new MemoryStream(biffValues, writable: false))
{
    var data = ExcelImportStore.ReadXls(input)[0];
    Check(data.Filas[0].Celdas[1].Valor == "70%", "BIFF mantiene porcentaje tipado.");
    Check(data.Filas[0].Celdas[2].Valor == "2026-10-05", "BIFF mantiene fecha tipada.");
    Check(data.Filas[1].Celdas[1].Error is not null, "Error BIFF no puede convertirse en un valor vacío válido.");
    Check(input.CanRead, "Validación BIFF no cierra el stream del llamador.");
}
void RejectBiff(byte[] bytes, string expected)
{
    using var input = new MemoryStream(bytes, writable: false);
    try { ExcelImportStore.ReadXls(input); throw new Exception("BIFF inseguro aceptado: " + expected); }
    catch (PlantillasApiException ex) { Check(ex.StatusCode == 400 && ex.Message.Contains(expected, StringComparison.OrdinalIgnoreCase), "Rechazo BIFF controlado: " + expected); }
}
RejectBiff(biffFormula, "fórmulas");
byte[] WorkbookBytes(byte[] bytes)
{
    using var input = new MemoryStream(bytes, writable: false);
    using var root = OpenMcdf.RootStorage.Open(input);
    using var workbook = root.OpenStream("Workbook");
    using var data = new MemoryStream(); workbook.CopyTo(data); return data.ToArray();
}
byte[] Compound(byte[] workbookBytes, string name = "Workbook", bool macro = false)
{
    using var output = new MemoryStream();
    using (var root = OpenMcdf.RootStorage.Create(output, OpenMcdf.Version.V3, OpenMcdf.StorageModeFlags.LeaveOpen))
    {
        using (var workbook = root.CreateStream(name)) workbook.Write(workbookBytes);
        if (macro) root.CreateStorage("_VBA_PROJECT_CUR");
    }
    return output.ToArray();
}
var rawValues = WorkbookBytes(biffValues);
var rawFormula = WorkbookBytes(biffFormula);
// Recortar únicamente padding de este fixture para ejercitar el mini stream OLE.
int UsedLength(byte[] bytes)
{
    var p = 0;
    while (p + 4 <= bytes.Length)
    {
        var id = BitConverter.ToUInt16(bytes, p); var length = BitConverter.ToUInt16(bytes, p + 2);
        if (id == 0 && length == 0) return p;
        p += 4 + length;
    }
    return p;
}
using (var mini = new MemoryStream(Compound(rawValues[..UsedLength(rawValues)], "Book")))
    Check(ExcelImportStore.ReadXls(mini)[0].Filas[0].Celdas[1].Valor == "70%", "BIFF Book en mini stream conserva valores.");
RejectBiff(Compound(rawFormula[..UsedLength(rawFormula)]), "fórmulas");
RejectBiff(Compound(rawValues, macro: true), "macros");
RejectBiff(biffValues[..700], ".xls");
var external = rawValues.ToArray();
// SUPBOOK externo sintético insertado entre registros completos, sin enlace activo.
external = external[..20].Concat(new byte[] { 0xae, 0x01, 0x04, 0x00, 0x01, 0x00, 0x02, 0x00 }).Concat(external[20..]).ToArray();
RejectBiff(Compound(external), "vínculos externos");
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
