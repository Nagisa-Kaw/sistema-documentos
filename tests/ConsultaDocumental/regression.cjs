// Regresión sin emitir documentos ni guardar plantillas/cambios de catálogo.
const h=require('../Produccion/helpers.cjs'),{chromium,request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const apiUrl='http://localhost:5139',webUrl='http://localhost:5161';
let sqlReadRetries=0;
const originalSql=h.sql;
h.sql=(...args)=>{
 for(let attempt=0;attempt<5;attempt++){
  try{return originalSql(...args);}catch(e){
   if(attempt===4||!String(e.stderr).includes('(10013)'))throw e;
   sqlReadRetries++;Atomics.wait(new Int32Array(new SharedArrayBuffer(4)),0,0,250);
  }
 }
};
(async()=>{let api,web,browser;const clients=[];let checks=0;try{
 api=await h.start('api',5139,{},'consulta-regression-api');web=await h.start('web',5161,{Api__BaseUrl:apiUrl},'consulta-regression-web');await api.ready();await web.ready();
 const anon=await request.newContext();clients.push(anon);let ready=false;for(let n=0;n<60;n++){if((await anon.get(apiUrl+'/health/ready')).status()===200){ready=true;break;}await h.pause(1000);}h.assert(ready);checks++;
 browser=await chromium.launch({channel:'chrome',headless:true});const ctx=await browser.newContext({viewport:{width:1440,height:1000}}),page=await ctx.newPage(),errors=[];page.on('pageerror',e=>errors.push(e.message));
 await page.goto(webUrl+'/Cuenta/Login');await page.locator('#Email').fill(h.credentials('Admin').email);await page.locator('#Password').fill(h.credentials('Admin').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL(webUrl+'/');
 const routes=['/','/Documentos/Buscar','/Documentos','/Documentos/Masiva','/Usuarios','/Auditoria','/Plantillas','/Instituciones','/TiposDocumento','/Firmantes','/Validacion','/Configuracion','/Configuracion/Diagnostico','/Cuenta/CambiarPassword'];
 for(const route of routes){h.assert.equal((await page.goto(webUrl+route)).status(),200);await page.waitForLoadState('networkidle');checks++;}
 const admin=ctx.request;const call=async(route,client=admin,status=200)=>{const r=await client.get(apiUrl+route);h.assert.equal(r.status(),status);checks++;return status===200?r.json():null;};
 for(const route of ['/api/usuarios','/api/auditoria','/api/plantillas','/api/instituciones','/api/tipos-documento','/api/firmantes','/api/documentos/publicaciones'])await call(route);
 // El socket local puede recibir 10013 transitorio; solo reintentos de lectura, con evidencia de todos los estados.
 const diagnostics=[];let diag;
 for(let attempt=0;attempt<5;attempt++){
  diag=await call('/api/configuracion/diagnostico');diagnostics.push({database:diag.databaseAvailable,storage:diag.storageAvailable,pendingMigrations:diag.pendingMigrations,renderer:diag.rendering.available});
  if(diag.databaseAvailable&&diag.storageAvailable&&diag.pendingMigrations===false&&diag.rendering.available)break;
  await h.pause(1000);
 }
 h.save('consulta-diagnostics-attempts.json',diagnostics);h.assert(diag.databaseAvailable&&diag.storageAvailable&&diag.pendingMigrations===false&&diag.rendering.available);checks++;
 const docs=await call('/api/documentos/buscar');h.assert.equal(docs.total,65);checks++;
 const stats=await call('/api/estadisticas/dashboard');const states=h.sql('SELECT Estado,COUNT(*) FROM Documento GROUP BY Estado').split(/\r?\n/).map(x=>x.split('\t'));for(const [key,total]of states){if(key==='REVOCADO')h.assert.equal(stats.revocados,Number(total));if(key==='CANCELADO')h.assert.equal(stats.cancelados,Number(total));}h.assert.equal(stats.generados,65);checks++;
 for(const d of docs.elementos.slice(0,3)){const historical=h.sql('SELECT t.Nombre,i.Nombre FROM Documento d JOIN PublicacionPlantilla p ON p.Id=d.PublicacionPlantillaId JOIN TipoDocumentoVersion t ON t.Id=p.TipoDocumentoVersionId JOIN PlantillaVersion v ON v.Id=p.PlantillaVersionId JOIN InstitucionVersion i ON i.Id=v.InstitucionVersionId WHERE d.Id='+d.id).split('\t');h.assert.equal(d.tipo,historical[0]);h.assert.equal(d.institucion,historical[1]);await call('/api/documentos/'+d.id+'/historial');await call('/api/documentos/'+d.id+'/firmas');checks+=2;}
 const existingId=Number(h.sql('SELECT DocumentoId FROM EmisionDocumento ORDER BY DocumentoId LIMIT 1'));
 const pdf=await admin.get(apiUrl+'/api/documentos/'+existingId+'/pdf');h.assert.equal(pdf.status(),200);h.assert((await pdf.body()).subarray(0,4).equals(Buffer.from('%PDF')));checks++;
 const canceled=Number(h.sql("SELECT Id FROM Documento WHERE Estado='CANCELADO' ORDER BY Id LIMIT 1"));const repeat=await admin.post(apiUrl+'/api/documentos/'+canceled+'/cancelar',{data:{motivo:'Duplicado',confirmado:true},headers:{'X-SistemaDocs-Request':'1'}});h.assert.equal(repeat.status(),409);checks++;
 await call('/api/documentos/'+canceled+'/reemision/datos');
 const lots=await call('/api/documentos/lotes');const lot=lots.find(x=>['Completado','CompletadoConErrores'].includes(x.estado));h.assert(lot);const state=await call('/api/documentos/lotes/'+lot.id);h.assert(state.exitosas>0);const zip=await admin.get(apiUrl+'/api/documentos/lotes/'+lot.id+'/pdfs.zip');h.assert.equal(zip.status(),200);h.assert((await zip.body()).subarray(0,2).equals(Buffer.from('PK')));checks++;
 const token=h.sql('SELECT TokenQr FROM EmisionDocumento WHERE DocumentoId='+existingId),code=h.sql('SELECT CodigoValidacion FROM EmisionDocumento WHERE DocumentoId='+existingId);await call('/api/validacion/documentos/'+token,anon);await call('/api/validacion/codigos/'+code,anon);
 for(const route of ['/api/documentos/buscar','/api/estadisticas/dashboard','/api/documentos/'+existingId+'/pdf','/api/usuarios','/api/auditoria','/api/plantillas'])await call(route,anon,401);
 for(const role of ['Emisor','Consulta','Disenador']){const c=await request.newContext();clients.push(c);h.assert.equal((await c.post(apiUrl+'/api/auth/login',{data:h.credentials(role),headers:{'X-SistemaDocs-Request':'1'}})).status(),200);await call('/api/documentos/buscar',c,role==='Disenador'?403:200);await call('/api/estadisticas/dashboard',c,role==='Disenador'?403:200);}
 await page.goto(webUrl+'/');await page.waitForFunction(()=>document.querySelector('#dashboardApp').getAttribute('aria-busy')==='false');h.assert.equal(await page.locator('#dashboardNotice').isVisible(),false);await page.screenshot({path:h.path.join(h.out,'dashboard-principal.png'),fullPage:true});
 await page.setViewportSize({width:390,height:844});await page.waitForTimeout(500);h.assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));await page.screenshot({path:h.path.join(h.out,'dashboard-movil.png'),fullPage:true});checks++;
 // Editor anterior: solo canvas local, sin guardar ni publicar en API.
 const editorOutput=h.execFileSync('node',[h.path.join(h.repo,'tests/Firmantes/editor-regression.cjs'),h.path.resolve(h.out,'../2026-09-21-firmantes')],{cwd:h.repo,encoding:'utf8',windowsHide:true,env:process.env,maxBuffer:2*1024*1024});h.fs.writeFileSync(h.path.join(h.out,'editor-regression.txt'),editorOutput);checks++;
 await page.getByRole('button',{name:'Cerrar sesión',exact:true}).click();await page.waitForURL(/Cuenta\/Login/);h.assert.equal((await admin.get(apiUrl+'/api/documentos')).status(),401);checks++;
 h.assert.equal(errors.length,0);h.assert.equal(Number(h.sql('SELECT COUNT(*) FROM Documento')),65);checks+=2;
 h.save('consulta-regression-result.json',{checks,routes,existingDocuments:65,existingPdf:true,existingZip:true,publicQr:true,manualValidation:true,rendererReady:true,editorRegression:true,noNewDocuments:true,browserErrors:errors,sqlReadRetries,diagnosticsAttempts:diagnostics.length});console.log('Regresión principal: '+checks+' comprobaciones, 14 pantallas y editor; sin emitir documentos.');
 }finally{for(const c of clients)await c.dispose();if(browser)await browser.close();if(web)await web.stop();if(api)await api.stop();}})().catch(h.reportFailure);
