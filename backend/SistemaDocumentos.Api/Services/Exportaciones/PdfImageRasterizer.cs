using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using SistemaDocumentos.Api.Services.Rendering;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Exportaciones;

// PDF.js solo recibe bytes de PDF verificados. Nunca JSON de diseño ni HTML de un cliente.
public sealed class PdfImageRasterizer(IOptions<RenderingOptions> rendering, IOptions<ExportOptions> configured) : IAsyncDisposable
{
    private readonly SemaphoreSlim launching = new(1);
    private IPlaywright? playwright;
    private IBrowser? browser;
    private const string Origin = "https://pdf-export.invalid/";
    private readonly IReadOnlyDictionary<string, string> assets = Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "RenderingAssets", "pdfjs"), "*", SearchOption.AllDirectories)
        .ToDictionary(p => Path.GetRelativePath(Path.Combine(AppContext.BaseDirectory, "RenderingAssets", "pdfjs"), p).Replace('\\','/'), p=>p);

    private async Task<IBrowser> BrowserAsync(CancellationToken ct)
    {
        await launching.WaitAsync(ct);
        try
        {
            if(browser?.IsConnected==true) return browser;
            if(browser!=null) { try { await browser.CloseAsync(); } catch(PlaywrightException) { } }
            playwright ??= await Playwright.CreateAsync();
            var environment = new Dictionary<string,string>();
            foreach(var key in new[]{"PATH","SystemRoot","WINDIR","TEMP","TMP","USERPROFILE","LOCALAPPDATA","HOME","LANG","LC_ALL","FONTCONFIG_PATH"})
                if(Environment.GetEnvironmentVariable(key) is {} value) environment[key]=value;
            // La misma ruta administrativa de Chromium; solo configuración, no path del request.
            var pending=playwright.Chromium.LaunchAsync(new() { Headless=true, Channel="chromium", ChromiumSandbox=true,
                ExecutablePath=string.IsNullOrEmpty(rendering.Value.ExecutablePath)?null:rendering.Value.ExecutablePath, Env=environment, Timeout=30000 });
            try { browser=await pending.WaitAsync(ct); }
            catch(OperationCanceledException) { _=CloseLateBrowser(pending); throw; }
            return browser;
        } finally { launching.Release(); }
    }
    private static async Task CloseLateBrowser(Task<IBrowser> pending) { try { await (await pending).CloseAsync(); } catch(PlaywrightException) { } }

    public async Task<int> RasterizeAsync(string pdfPath, string format, Func<int,byte[],Task> onPage, CancellationToken ct)
    {
        IBrowserContext? context=null;
        try
        {
            var engine=await BrowserAsync(ct);
            var pending=engine.NewContextAsync(new(){ Offline=true, ServiceWorkers=ServiceWorkerPolicy.Block, AcceptDownloads=false });
            try { context=await pending.WaitAsync(ct); }
            catch(OperationCanceledException) { _=CloseLateContext(pending); throw; }
            await context.RouteAsync("**/*",async route=> {
                var url=route.Request.Url;
                if(!url.StartsWith(Origin,StringComparison.Ordinal)) { await route.AbortAsync(); return; }
                var key=url[Origin.Length..];
                byte[]? data=null; string mime="application/octet-stream";
                if(key=="official.pdf") { data=await File.ReadAllBytesAsync(pdfPath,ct); mime="application/pdf"; }
                else if(assets.TryGetValue(key,out var asset)) { data=await File.ReadAllBytesAsync(asset,ct); if(key.EndsWith(".mjs"))mime="text/javascript"; }
                if(data==null) { await route.AbortAsync(); return; }
                await route.FulfillAsync(new(){ BodyBytes=data, ContentType=mime, Headers=new Dictionary<string,string>{{"Access-Control-Allow-Origin","*"},{"Cache-Control","no-store"}} });
            });
            var page=await context.NewPageAsync();
            await page.SetContentAsync("<!doctype html><meta charset='utf-8'><meta http-equiv='Content-Security-Policy' content=\"default-src 'none'; script-src https://pdf-export.invalid 'unsafe-inline'; connect-src https://pdf-export.invalid; font-src blob: data:; img-src blob: data:; worker-src 'none'; base-uri 'none'; form-action 'none'\"><title>Private PDF derivative</title>");
            await page.AddScriptTagAsync(new(){Url=Origin+"pdf.worker.mjs",Type="module"});
            await page.AddScriptTagAsync(new(){Url=Origin+"pdf.mjs",Type="module"});
            var count=await page.EvaluateAsync<int>("""
                async origin => {
                  const lib=globalThis.pdfjsLib;
                  const buffer=await (await fetch(origin+'official.pdf')).arrayBuffer();
                  window.sourcePdf=await lib.getDocument({data:new Uint8Array(buffer),isEvalSupported:false,stopAtErrors:true,
                    useWasm:false,useSystemFonts:true,enableXfa:false,standardFontDataUrl:origin+'standard_fonts/',cMapUrl:origin+'cmaps/',cMapPacked:true}).promise;
                  return sourcePdf.numPages;
                }
                """,Origin).WaitAsync(ct);
            if(count<1 || count>configured.Value.MaxImagePages) throw PlantillasApiException.BadRequest("El PDF supera el límite de páginas para exportar imágenes.");
            for(var i=1;i<=count;i++)
            {
                ct.ThrowIfCancellationRequested();
                var encoded=await page.EvaluateAsync<string>("""
                    async args => {
                      const p=await sourcePdf.getPage(args.number),v=p.getViewport({scale:args.dpi/72});
                      if(v.width*v.height>args.maxPixels || v.width>8000 || v.height>8000) throw Error('Image dimensions exceeded');
                      // Evitar una fila/columna extra por ruido de coma flotante (792 pt -> 1650.0000000000002).
                      const c=document.createElement('canvas');c.width=Math.ceil(v.width-1e-6);c.height=Math.ceil(v.height-1e-6);
                      const ctx=c.getContext('2d',{alpha:false});ctx.fillStyle='white';ctx.fillRect(0,0,c.width,c.height);
                      await p.render({canvasContext:ctx,viewport:v,background:'rgb(255,255,255)',intent:'print'}).promise;
                      const result=c.toDataURL(args.format==='png'?'image/png':'image/jpeg',.92).split(',')[1];
                      p.cleanup();c.width=0;c.height=0;return result;
                    }
                    """,new {number=i,dpi=ExportOptions.Dpi,maxPixels=configured.Value.MaxPagePixels,format}).WaitAsync(ct);
                await onPage(i,Convert.FromBase64String(encoded));
            }
            return count;
        }
        catch(PlaywrightException) { throw new PlantillasApiException(503,"Conversión no disponible","No se pudo convertir el PDF oficial a imagen. Reintenta o descarga el PDF."); }
        finally { if(context!=null) try { await context.CloseAsync().WaitAsync(TimeSpan.FromSeconds(5)); } catch(Exception e) when(e is PlaywrightException or TimeoutException) { } }
    }
    private static async Task CloseLateContext(Task<IBrowserContext> pending) { try { await (await pending).CloseAsync(); } catch(PlaywrightException) { } }
    public async ValueTask DisposeAsync() { if(browser!=null)try{await browser.CloseAsync();}catch(PlaywrightException){} playwright?.Dispose(); }
}
