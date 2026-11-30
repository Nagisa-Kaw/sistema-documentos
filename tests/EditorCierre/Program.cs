using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SistemaDocumentos.Api.Services.Documentos;
using SistemaDocumentos.Api.Services.Rendering;
using SistemaDocumentos.Api.Services.Plantillas;

var output=Path.GetFullPath(args[0]);
if(output.Contains("source\\repos\\SistemaDocumentos",StringComparison.OrdinalIgnoreCase)) throw new Exception("Evidencias externas");
var options=new RenderingOptions { ExecutablePath=args[1],MaxConcurrency=2 };
using var renderer=new ChromiumDocumentPdfRenderer(Options.Create(options),new HttpContextAccessor(),NullLogger<ChromiumDocumentPdfRenderer>.Instance);
using var cases=JsonDocument.Parse(File.ReadAllText(Path.Combine(output,"qa-designs.json")));
var results=new List<object>();
try {
 foreach(var item in cases.RootElement.EnumerateArray()){
  var design=item.GetProperty("design");var w=design.GetProperty("pageWidth").GetDecimal();var h=design.GetProperty("pageHeight").GetDecimal();
  var result=await renderer.RenderAsync(new DocumentRenderInput(Guid.NewGuid(),"QA-EDITOR-ONLY","https://example.invalid/qa-editor",w,h,design),CancellationToken.None);
  PdfEnvelopeValidator.Validate(result.Bytes,w,h);
  var name=item.GetProperty("name").GetString()!;await File.WriteAllBytesAsync(Path.Combine(output,name+"-server.pdf"),result.Bytes);
  results.Add(new{name,width=w,height=h,result.DurationMs});
 }
 foreach(var value in new[]{0,-1,3000}){
  using var bad=JsonDocument.Parse($"{{\"pageWidth\":{value},\"pageHeight\":792,\"canvas\":{{\"objects\":[]}}}}");
  try{DisenoStorage.Validate(bad.RootElement);throw new Exception("Invalid dimension accepted");}catch(PlantillasApiException e) when(e.StatusCode==400){}
 }
 foreach(var value in new[]{"\"NaN\"","null","true"}){
  using var bad=JsonDocument.Parse($"{{\"pageWidth\":{value},\"pageHeight\":792,\"canvas\":{{\"objects\":[]}}}}");
  try{DisenoStorage.Validate(bad.RootElement);throw new Exception("Invalid typed dimension accepted");}catch(PlantillasApiException e) when(e.StatusCode==400){}
 }
 foreach(var invalid in new[]{"minimum","font","spacing","box","grid"}){
  var node=JsonNode.Parse(cases.RootElement[0].GetProperty("design").GetRawText())!;
  var text=node["canvas"]!["objects"]!.AsArray().First(o=>o?["data"]?["textLayout"] is not null)!;
  if(invalid=="minimum")text["data"]!["textLayout"]!["minFontSize"]=161;
  if(invalid=="font")text["data"]!["textLayout"]!["fontFamily"]="Untrusted font";
  if(invalid=="spacing")text["lineHeight"]=99;
  if(invalid=="box")text["data"]!["textLayout"]!["boxWidth"]=-1;
  if(invalid=="grid")node["gridSize"]=10000;
  using var bad=JsonDocument.Parse(node.ToJsonString());
  try{DisenoStorage.Validate(bad.RootElement);throw new Exception("Invalid typography accepted");}catch(PlantillasApiException e) when(e.StatusCode==400){}
 }
 var activeBytes=await File.ReadAllBytesAsync(Path.Combine(output,"active-content-qa.pdf"));
 try { PdfEnvelopeValidator.Validate(activeBytes,612,792); throw new Exception("Active PDF accepted"); } catch(PlantillasApiException e) when(e.StatusCode==400){}
 var imageCoincidence=Path.Combine(output,"failed-preview-private.pdf");
 if(File.Exists(imageCoincidence)) PdfEnvelopeValidator.Validate(await File.ReadAllBytesAsync(imageCoincidence),612,792);
 await File.WriteAllTextAsync(Path.Combine(output,"server-render-result.json"),JsonSerializer.Serialize(results));
 Console.WriteLine($"{results.Count} PDFs QA: renderer oficial, dimensiones y guardas correctas.");
}finally{await renderer.StopAsync(CancellationToken.None);}
