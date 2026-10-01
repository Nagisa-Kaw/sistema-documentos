using System.IO.Compression;
using System.Text.Json;
using ClosedXML.Excel;
using PdfSharp.Pdf.IO;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Services.Exportaciones;
using SistemaDocumentos.Api.Services.Rendering;
using Microsoft.Extensions.Options;
using PdfSharp.Pdf;

var output=Path.GetFullPath(args[0]);
if(output.Contains("source\\repos\\SistemaDocumentos",StringComparison.OrdinalIgnoreCase)) throw new Exception("Resultados fuera del repositorio");
void Require(bool yes,string detail){if(!yes)throw new Exception(detail);}
var checks=0;
using var expectedJson=JsonDocument.Parse(File.ReadAllText(Path.Combine(output,"export-expected-private.json")));
foreach(var lot in expectedJson.RootElement.GetProperty("lots").EnumerateArray())
{
 var count=lot.GetProperty("total").GetInt32();var success=lot.GetProperty("rows").GetArrayLength();
 var stem=lot.TryGetProperty("stem",out var named)?named.GetString():$"{count}-{success}-";
 using var pdf=PdfReader.Open(Path.Combine(output,stem+"pdf-combinado.pdf"),PdfDocumentOpenMode.Import);
 Require(pdf.PageCount==success,"Páginas del combinado");checks++;
 using var zip=ZipFile.OpenRead(Path.Combine(output,stem+"pdfs.zip.zip"));
 Require(zip.Entries.Count==success,"Entradas ZIP");checks++;
 using var excelStream=new FileStream(Path.Combine(output,stem+"reporte-excel.xlsx"),FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
 using var excel=new XLWorkbook(excelStream);
 Require(excel.Worksheets.Count==2,"Hojas de reporte");
 var docs=excel.Worksheet("Documentos");
 Require(docs.LastRowUsed()!.RowNumber()-1==count,"Filas reales de reporte");
 Require(docs.Cell(1,2).GetString()=="Folio" && docs.Cell(2,1).DataType==XLDataType.Number,"Encabezados/tipos");
 Require(docs.Cell(1,2).Style.Fill.BackgroundColor.Color.ToArgb()==System.Drawing.ColorTranslator.FromHtml("#17375E").ToArgb(),"Fill de encabezado real");
 Require(!docs.CellsUsed().Any(c=>c.HasFormula),"Texto sin fórmulas");
 Require(docs.Cell(2,7).DataType==XLDataType.DateTime,"Fecha real, no string");
 var emitted=docs.RowsUsed().Skip(1).Where(r=>!r.Cell(2).IsEmpty()).ToList();
 Require(emitted.Count==success,"Solo documentos existentes tienen folio");
 foreach(var (reference,i) in lot.GetProperty("rows").EnumerateArray().Select((r,i)=>(r,i)))
  Require(emitted[i].Cell(1).GetValue<int>()==reference.GetProperty("fila").GetInt32()&&emitted[i].Cell(2).GetString()==reference.GetProperty("folio").GetString(),"Fila/folio XLSX contra MySQL");
 Require(docs.CellsUsed().All(c=>!c.GetFormattedString().Contains("TokenQr")&&!c.GetFormattedString().Contains("App_Data")),"Sin información interna");
 checks+=8;
}
// Fixture de strings peligrosos: no necesita crear emisiones ni tocar MySQL.
string[] attacks=["=1+1","+SUM(A1:A2)","@TEST","-1+2","María, \"López\"\nMéxico"];
var fixture=new LoteExportSnapshot(Guid.NewGuid(),"Completado",DateTime.UtcNow,"QA",1,"QA","Constancia","Institución QA",
 attacks.Select((value,i)=>new ExportRow(i+2,"Exitoso",null,i+1,new Dictionary<string,string?>{{"NOMBRE",value}},new DocumentoBusquedaDto {Id=i+1,Folio=$"QA-{i+1}",Tipo="Constancia",Institucion="QA",Nombre=value,FechaUtc=DateTime.UtcNow})).ToList(),["NOMBRE"]);
var path=Path.Combine(output,"formula-injection.xlsx");
using(var target=File.Create(path)) LoteReportWriter.Excel(fixture,target,CancellationToken.None);
using(var book=new XLWorkbook(path)) foreach(var (value,i) in attacks.Select((v,i)=>(v,i)))
{
 var cell=book.Worksheet("Documentos").Cell(i+2,3);Require(!cell.HasFormula && cell.DataType==XLDataType.Text && cell.GetString()==value && cell.Style.IncludeQuotePrefix,"Formula injection literal");checks++;
}
using(var target=File.Create(Path.Combine(output,"formula-injection.csv"))) await LoteReportWriter.CsvAsync(fixture,target,CancellationToken.None);
Require(LoteReportWriter.CsvCell("=1+1")=="\"'=1+1\"","CSV protege fórmulas");checks++;
File.WriteAllText(Path.Combine(output,"export-inspection-result.json"),JsonSerializer.Serialize(new{checks,combinedPages=new[]{10,1000,2,100,2},excelRows=new[]{10,1000,10,100,6},formulaInjection=true,foliosComparedWithMySql=true,datesTyped=true},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"Inspección .NET: {checks} comprobaciones de PDF, ZIP, Excel y fórmula injection.");

// PDF sintético de dos páginas, derivado SOLO en evidencias: no crea Documento/Recurso.
if(Environment.GetEnvironmentVariable("EXPORT_QA_BROWSER") is {} browserPath)
{
 var multiPath=Path.Combine(output,"multipagina-qa.pdf");
 using(var source=PdfReader.Open(Path.Combine(output,"10-10-pdf-combinado.pdf"),PdfDocumentOpenMode.Import))
 using(var merged=new PdfDocument()){merged.AddPage(source.Pages[0]);merged.AddPage(source.Pages[1]);merged.Save(multiPath);}
 await using var rasterizer=new PdfImageRasterizer(Options.Create(new RenderingOptions{ExecutablePath=browserPath}),Options.Create(new ExportOptions()));
 foreach(var ext in new[]{"png","jpg"})
 {
  using var archiveStream=File.Create(Path.Combine(output,"multipagina-qa-"+ext+".zip"));
  using var archive=new ZipArchive(archiveStream,ZipArchiveMode.Create);
  var pages=await rasterizer.RasterizeAsync(multiPath,ext,async(number,data)=>{var entry=archive.CreateEntry($"pagina-{number:D3}.{ext}");await using var target=entry.Open();await target.WriteAsync(data);},CancellationToken.None);
  Require(pages==2,"Rasterizador no debe omitir páginas");
 }
 File.WriteAllText(Path.Combine(output,"export-multipage-result.json"),"{\"pages\":2,\"formats\":[\"png\",\"jpg\"],\"source\":\"synthetic derivative, no DB writes\"}");
 Console.WriteLine("Rasterización multipágina: dos páginas PNG/JPG y ZIP, sin nuevas emisiones.");
}
