// Ejecutar prepare, reiniciar API/Web y ejecutar verify. No emite documentos.
const fs = require('node:fs'), path = require('node:path'), assert = require('node:assert/strict'), crypto = require('node:crypto');
const {execFileSync} = require('node:child_process');
const {chromium} = require(process.env.PLAYWRIGHT_MODULE_PATH || 'playwright');
const repo = path.resolve(__dirname, '../..'), out = path.resolve(process.argv[2]), mode = process.argv[3];
assert(!out.startsWith(repo + path.sep)); assert(['prepare','verify'].includes(mode));
const m = JSON.parse(fs.readFileSync(path.join(out, 'manifest.json')));
const previous = JSON.parse(fs.readFileSync(path.join(out, '../2026-09-21-firmantes/manifest.json')));
const secrets = Object.fromEntries(execFileSync('dotnet', ['user-secrets','list','--project',path.join(repo,'backend/SistemaDocumentos.Api')], {encoding:'utf8'}).trim().split(/\r?\n/).map(s => {const i=s.indexOf(' = '); return [s.slice(0,i),s.slice(i+3)];}));
const api='http://localhost:5139', web='http://localhost:5161', headers={'X-SistemaDocs-Request':'1'};
const checkpoint=path.join(out,'restart-checkpoint.json');
(async()=>{
 const browser=await chromium.launch({channel:'chrome',headless:true});
 try {
  const context=await browser.newContext({viewport:{width:1440,height:1000}}), page=await context.newPage();
  const errors=[];page.on('pageerror',e=>errors.push(e.message));
  await page.goto(web+'/Cuenta/Login'); await page.locator('#Email').fill(secrets['DevelopmentUsers:Admin:Email']); await page.locator('#Password').fill(secrets['DevelopmentUsers:Admin:Password']);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL(web+'/');
  if(mode==='prepare') {
   if(fs.existsSync(checkpoint)) {
    const old=JSON.parse(fs.readFileSync(checkpoint));
    const response=await context.request.get(api+`/api/documentos/${old.id}/reemision/${old.operation}`);
    if(response.status()===409){assert((await response.json()).detail.includes('expiró'));console.log('Preparación anterior expirada: 409 correcto, sin duplicación.');}
   }
   const operation=crypto.randomUUID();
   const r=await context.request.post(api+`/api/documentos/${previous.documentB.id}/reemision/preparar`, {headers,data:{idempotencia:operation,publicacionPlantillaId:previous.pubB,valores:{NOMBRE:'QA preparación recuperable sin emitir'},motivo:'ErrorDatos',confirmado:true}});
   assert.equal(r.status(),200);const body=await r.json();
   fs.writeFileSync(checkpoint,JSON.stringify({id:previous.documentB.id,operation,preparation:body.preparado.preparacionId}));
   console.log('Preparación persistida para verificar tras reinicio; original sin cambios.');return;
  }
  const saved=JSON.parse(fs.readFileSync(checkpoint));
  const pending=await context.request.get(api+`/api/documentos/${saved.id}/reemision/${saved.operation}`);
  assert.equal(pending.status(),200,'Ejecuta prepare y reinicia/verifica dentro de PreparacionMinutos (10 minutos localmente).');assert.equal((await pending.json()).preparado.preparacionId,saved.preparation);
  const source=await context.request.get(api+`/api/documentos/${saved.id}`);assert.equal((await source.json()).estado,'Vigente');
  // Una pestaña que no recibió la respuesta de confirmación recupera el mismo resultado.
  const countBefore=(await (await context.request.get(api+'/api/documentos')).json()).length;
  await page.goto(web+'/Documentos');
  await page.evaluate(({id,key})=>sessionStorage.setItem(`sistemadocs.reemision.${id}`,key),{id:m.replaceSource.id,key:m.replacementKey});
  await page.reload();await page.locator('#documentSearch').fill(m.replaceSource.folio);await page.locator(`[data-reissue="${m.replaceSource.id}"]`).click();
  await page.locator('#resumeReissue').click();await page.locator('#documentsNotice').filter({hasText:m.replaced.folio}).waitFor();
  assert.equal((await (await context.request.get(api+'/api/documentos')).json()).length,countBefore);
  assert.equal(await page.evaluate(id=>sessionStorage.getItem(`sistemadocs.reemision.${id}`),m.replaceSource.id),null);
  await page.reload();await page.locator('#documentSearch').fill(m.replaceSource.folio);await page.locator(`[data-history="${m.replaceSource.id}"]`).click();await page.locator('#documentHistoryModal.show').waitFor();await page.waitForTimeout(400);
  const styles=await page.locator('#documentHistoryModal .modal-content').evaluate(e=>({background:getComputedStyle(e).backgroundColor,opacity:getComputedStyle(e).opacity}));
  await page.screenshot({path:path.join(out,'historial-sustitucion.png'),fullPage:true});
  await page.locator('#documentHistoryModal [data-bs-dismiss]').click();await page.waitForTimeout(400);
  await page.setViewportSize({width:390,height:844});await page.reload();await page.locator('#documentSearch').fill(m.replaceSource.folio);await page.locator(`[data-history="${m.replaceSource.id}"]`).click();await page.waitForTimeout(400);
  assert(await page.locator('#documentHistoryModal .modal-content').evaluate(e=>{const r=e.getBoundingClientRect();return r.left>=0&&r.right<=innerWidth;}));
  await page.screenshot({path:path.join(out,'historial-movil.png'),fullPage:true});
  await page.locator('#documentHistoryModal [data-bs-dismiss]').click();await page.waitForTimeout(400);await page.locator('#documentSearch').fill(previous.documentB.folio);await page.locator(`[data-state="revocar"][data-document="${previous.documentB.id}"]`).click();await page.waitForTimeout(400);
  assert(await page.locator('#documentStateModal .modal-content').evaluate(e=>{const r=e.getBoundingClientRect();return r.left>=0&&r.right<=innerWidth;}));
  await page.screenshot({path:path.join(out,'revocacion-movil.png'),fullPage:true});
  await page.locator('#documentStateModal [data-bs-dismiss]').first().click();await page.waitForTimeout(400);
  // Carga/mapeo/preview nuevos, sin confirmar lote ni generar volumen.
  const excelDir=path.resolve(out,'../2026-09-18-lotes'), publication=JSON.parse(fs.readFileSync(path.join(excelDir,'publication.json')));
  await page.setViewportSize({width:1440,height:1000});await page.goto(web+'/Documentos/Masiva');
  await page.locator(`#batchPublication option[value="${publication.id}"]`).waitFor({state:'attached'});
  await page.locator('#batchPublication').selectOption(String(publication.id));
  await page.locator('#batchFile').setInputFiles(path.join(excelDir,'lote-5.xlsx'));await page.locator('#batchUpload').click();await page.locator('#batchMappingPanel').waitFor({state:'visible'});
  assert.equal(await page.locator('[data-batch-variable="NOMBRE"]').inputValue(),'0');assert.equal(await page.locator('[data-batch-variable="FECHA"]').inputValue(),'1');
  await page.locator('#batchPreview').click();await page.locator('#batchPreviewPanel').waitFor({state:'visible'});assert((await page.locator('#batchCounts').innerText()).includes('Filas válidas: 5'));
  assert.equal((await (await context.request.get(api+'/api/documentos')).json()).length,countBefore);
  await page.screenshot({path:path.join(out,'excel-preview-regresion.png'),fullPage:true});
  assert.deepEqual(errors,[]);console.log(JSON.stringify({restart:'Preparación idéntica recuperada',uiRetry:'Mismo sustituto, sin documentos nuevos',mobile:'Modales dentro del viewport',excel:'Carga, mapeo y preview de 5 filas, sin emitir',styles,jsErrors:errors.length}));
 }finally{await browser.close();}
})().catch(e=>{console.error(e.message);process.exitCode=1;});
