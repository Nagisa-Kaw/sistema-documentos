using System.Diagnostics;
using System.IO.Compression;
using Microsoft.Extensions.Options;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Firmantes;
using SistemaDocumentos.Api.Services.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Exportaciones;

public sealed class DocumentExportService(ApplicationDbContext db, DocumentosService documents, LotesService lots,
    ConsultaDocumentalService queries, CurrentUserAccessor user, ExportTemporaryStore temporary, ExportCapacity capacity,
    PdfImageRasterizer images, IOptions<ExportOptions> configured, ILogger<DocumentExportService> logger)
{
    private readonly ExportOptions options=configured.Value;

    public async Task<ExportFile> LotAsync(Guid id, string kind, CancellationToken ct)
    {
        // Autorizar antes de consumir capacidad; snapshot único y sin EF entities expuestas.
        var snapshot=await LoteExportSnapshot.ReadAsync(id,db,lots,queries,options,ct);
        return await RunAsync("Lote",id.ToString(),kind,async token=>{
            var output=temporary.Create();
            try
            {
                var suffix=snapshot.Partial?"-parcial":"";
                var count=snapshot.Rows.Count(x=>x.Document!=null);
                var pages=0;string mime,name;
                if(kind is "zip" or "pdf-combinado")
                {
                    if(kind=="zip" && !snapshot.Stable) throw PlantillasApiException.Conflict("Espera a que termine o se cancele el lote. El ZIP incluye solo documentos confirmados.");
                    if(count==0) throw PlantillasApiException.Conflict("El lote no tiene documentos confirmados para descargar.");
                    // Lista de referencias, no List<byte[]>; cada PDF se valida y abre por turno.
                    long bytes=0;
                    using var combined=kind=="pdf-combinado"?new PdfDocument():null;
                    using(var archive=kind=="zip"?new ZipArchive(output,ZipArchiveMode.Create,true):null)
                    {
                        foreach(var row in snapshot.Rows.Where(x=>x.Document!=null))
                        {
                            token.ThrowIfCancellationRequested();
                            var pdf=await VerifiedPdfAsync(row.DocumentId!.Value,token);
                            bytes+=new FileInfo(pdf.Ruta).Length;
                            var limit=kind=="zip"?options.MaxArchiveMb:options.MaxCombinedInputMb;
                            if(bytes>limit*1024L*1024) throw PlantillasApiException.BadRequest("El conjunto supera el tamaño permitido. Descarga documentos individuales.");
                            await using var source=File.OpenRead(pdf.Ruta);
                            if(archive!=null)
                            {
                                var entry=archive.CreateEntry(pdf.Nombre,CompressionLevel.Fastest);
                                await using var target=entry.Open(); await source.CopyToAsync(target,token);
                            }
                            else
                            {
                                using var input=PdfReader.Open(source,PdfDocumentOpenMode.Import);
                                if(input.PageCount==0 || pages+input.PageCount>options.MaxCombinedPages) throw PlantillasApiException.BadRequest("El conjunto supera el límite de páginas del combinado.");
                                foreach(var page in input.Pages) { token.ThrowIfCancellationRequested(); combined!.AddPage(page); pages++; }
                            }
                        }
                    }
                    if(combined!=null)
                    {
                        combined.Info.Title="Derivado de PDFs oficiales: lote "+id+suffix;
                        // PDFsharp conserva contenidos/páginas, no vuelve a dibujar las plantillas.
                        await Task.Run(()=>combined.Save(output,false),token);
                        token.ThrowIfCancellationRequested();
                        mime="application/pdf"; name=$"Lote-{id}-combinado{suffix}.pdf";
                    }
                    else { mime="application/zip";name=$"Lote-{id}-pdfs{suffix}.zip"; }
                }
                else if(kind=="folios") { await LoteReportWriter.CsvAsync(snapshot,output,token);mime="text/csv; charset=utf-8";name=$"Lote-{id}-folios{suffix}.csv"; }
                else if(kind=="reporte-excel") { await Task.Run(()=>LoteReportWriter.Excel(snapshot,output,token),token); token.ThrowIfCancellationRequested(); mime="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";name=$"Lote-{id}-reporte{suffix}.xlsx"; }
                else throw PlantillasApiException.BadRequest("Exportación desconocida.");
                output.Position=0;
                return new ExportFile(output,mime,name,count,pages);
            } catch { await output.DisposeAsync();throw; }
        },ct);
    }

    public async Task<ExportFile> ImageAsync(long id,string format,CancellationToken ct)
    {
        var pdf=await VerifiedPdfAsync(id,ct);
        return await RunAsync("Documento",id.ToString(),format,async token=>{
            var output=temporary.Create();
            try
            {
                // PDFsharp solo lee el número de páginas, PDF.js rasteriza los bytes oficiales.
                int expected;
                using(var input=PdfReader.Open(pdf.Ruta,PdfDocumentOpenMode.Import)) expected=input.PageCount;
                if(expected<1 || expected>options.MaxImagePages) throw PlantillasApiException.BadRequest("El documento supera el límite de páginas de imagen.");
                var stem=Path.GetFileNameWithoutExtension(pdf.Nombre);
                using(var archive=expected>1?new ZipArchive(output,ZipArchiveMode.Create,true):null)
                {
                    var pages=await images.RasterizeAsync(pdf.Ruta,format,async (number,data)=>{
                        if(archive==null) await output.WriteAsync(data,token);
                        else { var entry=archive.CreateEntry($"{stem}-pagina-{number:D3}.{format}",CompressionLevel.Fastest); await using var target=entry.Open(); await target.WriteAsync(data,token); }
                    },token);
                    if(pages!=expected) throw PlantillasApiException.Conflict("No se pudieron exportar todas las páginas.");
                }
                output.Position=0;
                return new ExportFile(output,expected>1?"application/zip":format=="png"?"image/png":"image/jpeg",
                    expected>1?$"{stem}-{format}-paginas.zip":$"{stem}.{format}",1,expected);
            } catch { await output.DisposeAsync();throw; }
        },ct);
    }

    private async Task<PdfExistente> VerifiedPdfAsync(long id,CancellationToken ct)
    {
        try { return await documents.GetPdfAsync(id,ct); }
        catch(PlantillasApiException e) when(e.StatusCode==409)
        {
            logger.LogWarning("Official PDF integrity check failed document {Reference}",id);
            throw;
        }
    }

    private async Task<ExportFile> RunAsync(string entity,string reference,string kind,Func<CancellationToken,Task<ExportFile>> action,CancellationToken ct)
    {
        using var slot=await capacity.EnterAsync(ct);
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
        var started=Stopwatch.GetTimestamp();ExportFile? file=null;
        try
        {
            file=await action(timeout.Token);
            timeout.Token.ThrowIfCancellationRequested();
            db.Bitacoras.Add(new Bitacora { UsuarioId=await user.GetRequiredUserIdAsync(ct),Entidad=entity,EntidadId=reference,
                Accion="ExportacionPreparada",Detalle="Formato: "+kind,CreadoEn=DateTime.UtcNow });
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Export prepared kind {Kind} entity {Entity} reference {Reference} elapsedMs {ElapsedMs} bytes {Bytes}",kind,entity,reference,Stopwatch.GetElapsedTime(started).TotalMilliseconds,file.Stream.Length);
            return file;
        }
        catch(Exception e)
        {
            if(file!=null) await file.Stream.DisposeAsync();
            logger.LogWarning("Export failed kind {Kind} entity {Entity} reference {Reference} type {ErrorType}",kind,entity,reference,e.GetType().Name);
            if(ct.IsCancellationRequested) throw new OperationCanceledException(ct);
            if(e is OperationCanceledException) throw new PlantillasApiException(504,"Exportación excedida","La exportación excedió el tiempo permitido. Los documentos oficiales permanecen intactos.");
            if(e is IOException or UnauthorizedAccessException) throw new PlantillasApiException(503,"Exportación no disponible","No hay capacidad temporal o el recurso no está disponible. Contacta al administrador.");
            if(e is PdfReaderException) throw PlantillasApiException.Conflict("El PDF oficial no puede procesarse de forma segura. Contacta al administrador.");
            throw;
        }
    }
}
