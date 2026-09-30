const {fs,path,assert,repo,out,sql,credentials,save}=require('./helpers.cjs');
const crypto=require('node:crypto'),{chromium,request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const api='http://localhost:5139',web='http://localhost:5161',headers={'X-SistemaDocs-Request':'1'};
let checks=0;const ok=(condition,message)=>{assert(condition,message);checks++;};
const counts=()=>sql('SELECT (SELECT COUNT(*) FROM Documento),(SELECT COUNT(*) FROM EmisionDocumento),(SELECT COUNT(*) FROM DocumentoFirma),(SELECT COUNT(*) FROM Recurso)');
async function json(client,url,method='GET',data,status=200){const r=await client.fetch(api+url,{method,data,headers});assert.equal(r.status(),status,url.split('/').slice(0,4).join('/'));checks++;return r;}
(async()=>{
 const browser=await chromium.launch({channel:'chrome',headless:true});
 try{
  const ctx=await browser.newContext({viewport:{width:1440,height:1000}}),page=await ctx.newPage(),errors=[];page.on('pageerror',e=>errors.push(e.message));
  await page.goto(web+'/Cuenta/Login');await page.locator('#Email').fill(credentials('Admin').email);await page.locator('#Password').fill(credentials('Admin').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL(web+'/');
  const admin=ctx.request,anon=await request.newContext();
  for(const base of [api,web]){const r=await anon.get(base+'/health/live',{headers:{'X-Correlation-ID':'qa-production-123'}});ok(r.status()===200,'live');ok(r.headers()['x-correlation-id']==='qa-production-123','correlation');ok(r.headers()['x-content-type-options']==='nosniff','nosniff');ok(r.headers()['x-frame-options']==='DENY','frame');ok(r.headers()['content-security-policy'].includes("frame-ancestors 'none'"),'csp');}
  ok((await anon.get(api+'/health/ready')).status()===200,'ready');
  const diagnostic=await (await json(admin,'/api/configuracion/diagnostico')).json();ok(diagnostic.databaseAvailable&&diagnostic.storageAvailable&&diagnostic.pendingMigrations===false,'diagnostic');ok(!/password|connectionString|RootPath|TokenQr|\\Users\\/i.test(JSON.stringify(diagnostic)),'sanitized diagnostic');
  for(const role of ['Anonimo','Disenador','Emisor','Consulta','Admin']){const c=await request.newContext();if(role!=='Anonimo')await json(c,'/api/auth/login','POST',credentials(role));await json(c,'/api/configuracion/diagnostico','GET',undefined,role==='Anonimo'?401:role==='Admin'?200:403);await c.dispose();}
  for(const route of ['/','/Usuarios','/Auditoria','/Documentos','/Plantillas','/Instituciones','/TiposDocumento','/Firmantes','/Configuracion/Diagnostico','/Documentos/Masiva','/Validacion']){const r=await page.goto(web+route);ok(r.status()===200,'route '+route);await page.waitForLoadState('networkidle');ok(!page.url().includes('/Cuenta/Login'),'authenticated route');ok(r.headers()['cache-control'].includes('no-store'),'private cache');}
  await page.goto(web+'/Configuracion');await page.waitForLoadState('networkidle');await page.screenshot({path:path.join(out,'diagnostico.png'),fullPage:true});
  await page.setViewportSize({width:390,height:844});await page.waitForTimeout(500);ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),'config responsive');await page.screenshot({path:path.join(out,'diagnostico-mobile.png'),fullPage:true});await page.setViewportSize({width:1440,height:1000});
  await page.goto(web+'/Documentos');await page.waitForFunction(()=>!!window.DocumentoRenderer);
  const prep=async()=> (await json(admin,'/api/documentos/preparar','POST',{publicacionPlantillaId:9,valores:{NOMBRE:'QA Preparación producción'}})).json();
  const prepare=await prep();const pdf=await page.evaluate(p=>window.DocumentoRenderer.renderPdf(p),prepare);
  const before=counts();
  const bad=[['no-pdf',Buffer.from('not a PDF').toString('base64')],['mime','data:image/png;base64,'+pdf],['empty',''],['oversize','A'.repeat(4*Math.ceil((25*1024*1024+1)/3))],['truncated',Buffer.from(Buffer.from(pdf,'base64').subarray(0,80)).toString('base64')]];
  for(const [name,content]of bad){const p=await prep();const r=await json(admin,'/api/documentos/generar','POST',{preparacionId:p.preparacionId,pdfBase64:content},400);const d=await r.json();ok(!!d.correlationId,'error correlation '+name);ok(!d.instance&&!/stackTrace|\\Users\\|SELECT /i.test(JSON.stringify(d)),'sanitized error');ok(counts()===before,'no partial rows '+name);}
  // Otro actor no debe consumir una preparación ajena.
  const emitter=await request.newContext();await json(emitter,'/api/auth/login','POST',credentials('Emisor'));
  await json(emitter,'/api/documentos/generar','POST',{preparacionId:prepare.preparacionId},404);ok(counts()===before,'wrong actor no partial');
  const mpath=path.join(out,'document-manifest.json');let document;
  if(fs.existsSync(mpath))document=JSON.parse(fs.readFileSync(mpath));
  else{document=await (await json(admin,'/api/documentos/generar','POST',{preparacionId:prepare.preparacionId},201)).json();save('document-manifest.json',document);const replay=await (await json(admin,'/api/documentos/generar','POST',{preparacionId:prepare.preparacionId},201)).json();ok(replay.id===document.id,'replay');}
  const download=await json(admin,`/api/documentos/${document.id}/pdf`),bytes=await download.body();ok(download.headers()['content-type']==='application/pdf','pdf mime');ok(download.headers()['content-disposition'].includes('.pdf'),'disposition');ok(download.headers()['cache-control'].includes('no-store'),'pdf cache');
  const stored=sql(`SELECT r.Uri,r.Sha256 FROM EmisionDocumento e JOIN Recurso r ON r.Id=e.PdfRecursoId WHERE e.DocumentoId=${Number(document.id)}`).split('\t');ok(crypto.createHash('sha256').update(bytes).digest('hex')===stored[1].toLowerCase(),'pdf hash');ok(stored[0].startsWith('documentos/'),'internal resource path');fs.writeFileSync(path.join(out,'documento-produccion-qa.pdf'),bytes);
  ok((await (await json(anon,'/api/validacion/codigos/'+document.codigoValidacion)).json()).esValido,'manual');
  const token=sql(`SELECT TokenQr FROM EmisionDocumento WHERE DocumentoId=${Number(document.id)}`);ok((await (await json(anon,'/api/validacion/documentos/'+token)).json()).esValido,'public QR');
  for(const route of [`/api/documentos/${document.id}`,`/api/documentos/${document.id}/pdf`,'/api/usuarios','/api/auditoria','/api/plantillas'])await json(anon,route,'GET',undefined,401);
  const invalid=await anon.get(api+'/api/validacion/documentos/not-a-token');ok([200,404].includes(invalid.status()),'invalid token');
  const csrf=await admin.post(web+'/Cuenta/Logout');ok(csrf.status()===400,'logout antiforgery');
  await page.goto(web+'/');const logout=page.locator('form[action="/Cuenta/Logout"]');await logout.locator('button').click();await page.waitForURL(u=>u.pathname.includes('/Cuenta/Login'));await json(admin,'/api/documentos','GET',undefined,401);ok((await (await json(anon,'/api/validacion/codigos/'+document.codigoValidacion)).json()).esValido,'public after logout');
  await anon.dispose();await emitter.dispose();ok(errors.length===0,'JS errors');save('operational-result.json',{checks,documentId:document.id,folio:document.folio,javascriptErrors:errors,invalidPdfCases:bad.map(x=>x[0]),partialRows:false});console.log(JSON.stringify({checks,folio:document.folio,javascriptErrors:errors}));
 }finally{await browser.close();}
})().catch(require('./helpers.cjs').reportFailure);
