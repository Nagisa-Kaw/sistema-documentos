// Verificación después de reiniciar: exclusivamente lecturas, sin nuevas emisiones/versiones.
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict'),crypto=require('node:crypto');
const {execFileSync}=require('node:child_process');
const {chromium,request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const repo=path.resolve(__dirname,'../..'),out=path.resolve(process.argv[2]);assert(!out.startsWith(repo+path.sep));
const m=JSON.parse(fs.readFileSync(path.join(out,'manifest.json'))),api='http://localhost:5139',web='http://localhost:5161';
const secrets=Object.fromEntries(execFileSync('dotnet',['user-secrets','list','--project',path.join(repo,'backend/SistemaDocumentos.Api')],{encoding:'utf8'}).trim().split(/\r?\n/).map(s=>{const i=s.indexOf(' = ');return[s.slice(0,i),s.slice(i+3)];}));
let checks=0;
const get=async(client,url)=>{const r=await client.get(api+url);assert.equal(r.status(),200);checks++;return r.json();};
(async()=>{
 const browser=await chromium.launch({channel:'chrome',headless:true});
 try{
  const ctx=await browser.newContext({viewport:{width:1440,height:1000}}),page=await ctx.newPage(),errors=[];page.on('pageerror',e=>errors.push(e.message));
  await page.goto(web+'/Cuenta/Login');await page.locator('#Email').fill(secrets['DevelopmentUsers:Admin:Email']);await page.locator('#Password').fill(secrets['DevelopmentUsers:Admin:Password']);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL(web+'/');
  const admin=ctx.request,anon=await request.newContext();
  const i=await get(admin,`/api/instituciones/${m.institution}`);assert.equal(i.versiones.length,3);assert.equal(i.versiones[2].nombre,'Instituto de Pruebas Documentales');assert.equal(i.versiones[1].nombre,'Instituto de Pruebas Documentales A.C.');
  assert.equal((await get(admin,`/api/tipos-documento/${m.typeC}`)).versiones.length,2);
  const docs=[m.documentA,m.documentB,m.documentD,m.preparedBeforeChange,m.concurrent0,m.concurrent1,m.concurrent2,m.reissued,...m.batch,...m.concurrentConfirm];
  for(const d of docs){const record=await get(admin,`/api/documentos/${d.id}`);assert.equal(record.folio,d.folio);const publicData=await get(anon,'/api/validacion/codigos/'+record.codigoValidacion);assert(publicData.esValido);const r=await admin.get(api+`/api/documentos/${d.id}/pdf`);assert.equal(r.status(),200);assert.deepEqual(await r.body(),fs.readFileSync(path.join(out,d.folio+'.pdf')));checks++;}
  assert.equal(crypto.createHash('sha256').update(fs.readFileSync(path.join(out,m.documentA.folio+'.pdf'))).digest('hex'),m.hashA);
  const pub=(await get(admin,'/api/documentos/publicaciones')).find(x=>x.id===m.pubC);for(const key of ['INSTITUCION','SIGLAS_INSTITUCION','TIPO_DOCUMENTO'])assert(pub.variables.find(v=>v.clave===key).automatica);
  // Terminar también las peticiones de datos: navegar antes las cancela durante OpenConnectionAsync.
  for(const route of ['/','/Documentos','/Usuarios','/Configuracion','/Validacion','/Firmantes','/Documentos/Masiva','/Instituciones','/TiposDocumento']){assert.equal((await page.goto(web+route)).status(),200);await page.waitForLoadState('networkidle');assert(!page.url().includes('/Cuenta/Login'));checks++;}
  await page.goto(web+'/Plantillas');await page.waitForFunction(()=>window.SistemaDocumentosPlantillasApi?.isReady);
  await page.locator('#storedTemplateSelect').selectOption(String(m.templateC));await page.locator('#storedVersionSelect option[value="3"]').waitFor({state:'attached'});await page.locator('#storedVersionSelect').selectOption('3');await page.locator('#openStoredTemplate').click();await page.waitForFunction(()=>document.querySelector('#templatePersistenceBadge')?.textContent.includes('3'));
  await page.locator('#saveNewVersion').click();await page.locator('#newVersionModal.show').waitFor();assert.equal(await page.locator('#newVersionInstitution').inputValue(),String(m.institutionV2));assert.equal(await page.locator('#newVersionDocumentType').inputValue(),String(m.typeC));
  await page.locator('#newVersionInstitution').selectOption('1');const options=await page.locator('#newVersionDocumentType option').evaluateAll(xs=>xs.map(x=>x.value));assert.deepEqual(options,['1']);await page.locator('#newVersionInstitution').selectOption(String(m.institutionV2));const qaOptions=await page.locator('#newVersionDocumentType option').evaluateAll(xs=>xs.map(x=>Number(x.value)));assert.deepEqual(qaOptions.sort(),[m.typeC,m.typeR].sort());
  await page.screenshot({path:path.join(out,'editor-catalogos.png'),fullPage:true});await page.locator('#newVersionModal [data-bs-dismiss="modal"]').first().click();await page.locator('#newVersionModal').waitFor({state:'hidden'});
  for(const key of ['INSTITUCION','SIGLAS_INSTITUCION','TIPO_DOCUMENTO']){const b=page.locator(`[data-variable="{{${key}}}"]`);await b.evaluate(el=>{const d=el.closest('details');if(d)d.open=true;});await b.click();}
  await page.goto(web+'/Instituciones');await page.locator('#catalogApp[aria-busy="false"]').waitFor();await page.locator(`[data-edit="${m.institution}"]`).click();await page.locator('#catalogEditModal.show').waitFor();assert.equal(await page.locator('#catalogName').inputValue(),'Instituto de Pruebas Documentales A.C.');await page.setViewportSize({width:390,height:844});await page.waitForTimeout(500);await page.screenshot({path:path.join(out,'institucion-editar-mobile.png'),fullPage:true});assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));assert((await page.locator('#catalogEditModal .modal-content').boundingBox()).x>=0);
  await page.goto(web+'/TiposDocumento');await page.locator('#catalogApp[aria-busy="false"]').waitFor();await page.locator(`[data-edit="${m.typeC}"]`).click();await page.locator('#catalogEditModal.show').waitFor();assert(await page.locator('#catalogInstitution').isDisabled());assert(await page.locator('#catalogCode').isDisabled());assert.equal(await page.locator('#catalogPrefix').inputValue(),'CQAN');await page.waitForTimeout(500);await page.screenshot({path:path.join(out,'tipo-editar-mobile.png'),fullPage:true});assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));
  await anon.dispose();assert.deepEqual(errors,[]);console.log(JSON.stringify({checks,persistence:'15 documentos y PDF idénticos después de reiniciar',catalogs:'3 versiones institución/2 tipo',editor:'origen conservado, filtros y variables automáticas OK',ui:'rutas 200, modales móviles sin overflow',javascriptErrors:0}));
 }finally{await browser.close();}
})().catch(e=>{console.error(e.stack);process.exitCode=1;});
