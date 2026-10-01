const h=require('../Produccion/helpers.cjs'),{request,chromium}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright'),http=require('node:http');
const out=h.out,qa='sistema_documentos_lotes_qa_20260929',old=h.path.resolve(out,'../2026-09-29-lotes-background'),manifest=JSON.parse(h.fs.readFileSync(h.path.join(out,'export-manifest.json')));
const env={ConnectionStrings__DefaultConnection:h.connection.replace(/database=[^;]+/i,'database='+qa),Storage__RootPath:h.path.join(old,'storage'),DataProtection__KeysPath:h.path.join(old,'keys'),DataProtection__ProtectionMode:'Dpapi',Documentos__PublicBaseUrl:'http://localhost:5176',Cors__AllowedOrigins__0:'http://localhost:5176',Lotes__WorkerEnabled:'false'};
let checks=0;const result={};
async function login(url,role='Emisor'){const c=await request.newContext();h.assert.equal((await c.post(url+'/api/auth/login',{data:h.credentials(role),headers:{'X-SistemaDocs-Request':'1'}})).status(),200);return c;}
(async()=>{let api,web,browser,c;try{
 api=await h.start('api',5147,env,'export-edge-api');await api.ready();const url='http://localhost:5147';c=await login(url);
 for(const row of [{count:100,state:'Completado'},{count:6,state:'CompletadoConErrores'}]){
  const lot=h.sql("SELECT l.Id FROM Lote l JOIN LoteDetalle d ON d.LoteId=l.Id WHERE l.Estado='"+row.state+"' GROUP BY l.Id HAVING COUNT(*)="+row.count+' LIMIT 1',qa);
  for(const [route,extension] of [['pdfs.zip','zip'],['pdf-combinado','pdf'],['folios','csv'],['reporte-excel','xlsx']]){
   const r=await c.get(url+'/api/documentos/lotes/'+lot+'/'+route,{timeout:240000});h.assert.equal(r.status(),200);h.fs.writeFileSync(h.path.join(out,'extra-'+row.count+'-'+route+'.'+extension),await r.body());checks++;
  }
 }
 // Dos solicitudes válidas: una admite generación, la otra recibe backpressure; luego puede reintentar.
 const first=c.get(url+'/api/documentos/lotes/'+manifest.thousand.id+'/pdf-combinado',{timeout:240000});await h.pause(500);
 const other=await login(url,'Admin');
 const second=await other.get(url+'/api/documentos/'+manifest.documentId+'/png');h.assert.equal(second.status(),429);
 h.assert.equal((await first).status(),200);checks+=2;
 const retry=await other.get(url+'/api/documentos/'+manifest.documentId+'/png');h.assert.equal(retry.status(),200);h.assert(retry.headers()['content-type'].startsWith('image/png'));checks++;
 await other.dispose();result.concurrency='Emisor + Administrador: 200 + 429 y reintento 200, capacidad global respetada';
 // Interrumpir cuando ya existe el temporal de una exportación, no antes de iniciar.
 const state=await c.storageState(),cookies=state.cookies.map(x=>x.name+'='+x.value).join(';');
 const temp=h.path.join(old,'storage','.temporary','exportaciones');
 const aborted=http.get(url+'/api/documentos/lotes/'+manifest.thousand.id+'/pdf-combinado',{headers:{Cookie:cookies}},res=>res.resume());aborted.on('error',()=>{});
 let started=false;for(let i=0;i<200;i++){if(h.fs.existsSync(temp)&&h.fs.readdirSync(temp).length){started=true;break;}await h.pause(25);}h.assert(started);aborted.destroy();
 let clean=false;for(let i=0;i<200;i++){if(h.fs.readdirSync(temp).length===0){clean=true;break;}await h.pause(50);}h.assert(clean);checks++;result.interruptionCleanup=true;
 // UI QA y responsive: no generar ni ejecutar acciones de lote.
 web=await h.start('web',5176,{...env,Api__BaseUrl:url},'export-edge-web');await web.ready();
 browser=await chromium.launch({channel:'chrome',headless:true});const context=await browser.newContext({viewport:{width:1440,height:1000}}),page=await context.newPage(),errors=[];page.on('pageerror',e=>errors.push(e.message));
 await page.goto('http://localhost:5176/Cuenta/Login');await page.locator('#Email').fill(h.credentials('Emisor').email);await page.locator('#Password').fill(h.credentials('Emisor').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL('http://localhost:5176/');
 await page.goto('http://localhost:5176/Documentos/Masiva?lote='+manifest.thousand.id);await page.waitForSelector('#batchResult:not([hidden])');await page.locator('.export-menu summary').click();h.assert(await page.locator('#batchCombined').isVisible());h.assert((await page.locator('#batchExportScope').textContent()).includes('1000'));await page.screenshot({path:h.path.join(out,'exportaciones-lote-desktop.png'),fullPage:true});checks++;
 await page.setViewportSize({width:390,height:844});h.assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));await page.screenshot({path:h.path.join(out,'exportaciones-lote-movil.png'),fullPage:true});checks++;
 await page.goto('http://localhost:5176/Documentos/Buscar');await page.waitForFunction(()=>document.querySelector('#searchApp').getAttribute('aria-busy')==='false');h.assert(await page.getByText('Imagen derivada',{exact:true}).first().isVisible());checks++;
 await page.goto('http://localhost:5176/Documentos?documento='+manifest.documentId);await page.waitForSelector('#documentHistoryModal.show');h.assert(await page.getByRole('link',{name:'PDF oficial',exact:true}).isVisible());await page.getByText('Exportar como imagen',{exact:true}).click();h.assert(await page.getByRole('link',{name:'PNG · 150 DPI'}).isVisible());await page.screenshot({path:h.path.join(out,'exportaciones-detalle.png'),fullPage:true});checks++;
 h.assert.equal(errors.length,0);result.ui=true;
 await browser.close();browser=null;await web.stop();web=null;await c.dispose();c=null;await api.stop();api=null;
 // Timeout real durante rasterización. No tocar la configuración persistida.
 api=await h.start('api',5147,{...env,Exportaciones__TimeoutSeconds:'1'},'export-timeout-api');await api.ready();c=await login(url);
 h.assert.equal((await c.get(url+'/api/documentos/'+manifest.documentId+'/png')).status(),504);checks++;result.timeout504=true;
 await c.dispose();c=null;await api.stop();api=null;
 // Browser ausente: falla segura, PDF individual sigue disponible.
 api=await h.start('api',5147,{...env,Rendering__ExecutablePath:h.path.join(out,'browser-no-instalado.exe')},'export-unavailable-api');await api.ready();c=await login(url);
 h.assert.equal((await c.get(url+'/api/documentos/'+manifest.documentId+'/png')).status(),503);h.assert.equal((await c.get(url+'/api/documentos/'+manifest.documentId+'/pdf')).status(),200);checks+=2;result.browserUnavailable503=true;
 await c.dispose();c=null;await api.stop();api=null;
 // Principal: históricos cancelados y revocados siguen descargables sin marcas retroactivas.
 api=await h.start('api',5147,{Lotes__WorkerEnabled:'false'},'export-main-api');await api.ready();c=await login(url,'Admin');
 for(const status of ['CANCELADO','REVOCADO']){const id=h.sql("SELECT Id FROM Documento WHERE Estado='"+status+"' LIMIT 1");h.assert(id);for(const kind of ['png','jpg']){const r=await c.get(url+'/api/documentos/'+id+'/'+kind);h.assert.equal(r.status(),200);h.fs.writeFileSync(h.path.join(out,status.toLowerCase()+'.'+kind),await r.body());checks++;}const token=h.sql('SELECT TokenQr FROM EmisionDocumento WHERE DocumentoId='+id);const anon=await request.newContext();const validation=await (await anon.get(url+'/api/validacion/documentos/'+token)).json();h.assert(JSON.stringify(validation).toUpperCase().includes(status));await anon.dispose();checks++;}
 result.invalidatedHistorical=true;
 h.save('export-edge-result.json',{checks,...result});console.log('Bordes/UI: '+checks+' comprobaciones; '+JSON.stringify(result));
 }finally{if(browser)await browser.close();if(web)await web.stop();if(c)await c.dispose();if(api)await api.stop();}})().catch(h.reportFailure);
