// QA LOCAL: invalida solamente muestras expresas de la fase anterior y emite 3 muestras como máximo.
// Reutilizar el mismo manifest permite repetir sin crear volumen. Nunca imprime códigos/tokens/credenciales.
const fs = require('node:fs'), path = require('node:path'), assert = require('node:assert/strict'), crypto = require('node:crypto');
const { execFileSync } = require('node:child_process');
const { chromium, request } = require(process.env.PLAYWRIGHT_MODULE_PATH || 'playwright');
const repo = path.resolve(__dirname, '../..'), out = path.resolve(process.argv[2]);
assert(!out.startsWith(repo + path.sep)); fs.mkdirSync(out, { recursive: true });
const previous = JSON.parse(fs.readFileSync(path.join(out, '../2026-09-21-firmantes/manifest.json')));
const single = JSON.parse(fs.readFileSync(path.join(out, '../2026-09-21-firmantes/sin-firmantes/individual.json')));
const file = path.join(out, 'manifest.json'), m = fs.existsSync(file) ? JSON.parse(fs.readFileSync(file)) : {};
const save = () => fs.writeFileSync(file, JSON.stringify(m, null, 2));
const api = 'http://localhost:5139', web = 'http://localhost:5161', headers = { 'X-SistemaDocs-Request': '1' };
const secrets = Object.fromEntries(execFileSync('dotnet', ['user-secrets', 'list', '--project', path.join(repo, 'backend/SistemaDocumentos.Api')], { encoding: 'utf8' }).trim().split(/\r?\n/).map(s => { const n = s.indexOf(' = '); return [s.slice(0,n), s.slice(n+3)]; }));
const cfg = Object.fromEntries(secrets['ConnectionStrings:DefaultConnection'].split(';').filter(x => x.includes('=')).map(s => { const n=s.indexOf('='); return [s.slice(0,n).trim().toLowerCase(),s.slice(n+1)]; }));
const sql = q => execFileSync('C:/Program Files/MySQL/MySQL Server 8.0/bin/mysql.exe', ['-h','127.0.0.1','-P','3306','-u',cfg['user id']||cfg.uid||cfg.user,'-D','sistema_documentos','--batch','--skip-column-names','-e',q], { encoding:'utf8', env:{...process.env,MYSQL_PWD:cfg.password} }).trim();
let checks = 0;
async function call(client, route, method='GET', data, expected=200) {
    const r=await client.fetch(api+route,{method,data,headers});
    assert.equal(r.status(),expected,`${method} ${route.replace(/[a-f0-9]{48,}/g,'[codigo]')}: HTTP inesperado`);checks++;
    const body=await r.text(); return body?JSON.parse(body):null;
}
const credentials = role => ({email:secrets[`DevelopmentUsers:${role}:Email`],password:secrets[`DevelopmentUsers:${role}:Password`]});
const sha = bytes => crypto.createHash('sha256').update(bytes).digest('hex');
(async()=>{
 const browser=await chromium.launch({channel:'chrome',headless:true});
 try {
  const ctx=await browser.newContext({viewport:{width:1440,height:1000}}), page=await ctx.newPage(), errors=[];
  page.on('pageerror',e=>errors.push(e.message));
  await page.goto(web+'/Cuenta/Login');await page.locator('#Email').fill(credentials('Admin').email);await page.locator('#Password').fill(credentials('Admin').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL(web+'/');
  const admin=ctx.request, anon=await request.newContext();
  try {
   m.cancel ??= previous.batch[4]; m.revoke ??= single; m.reissueSource ??= previous.documentA; m.replaceSource ??= previous.batch[0];save();
   const pdf=async(id,name)=>{const r=await admin.get(api+`/api/documentos/${id}/pdf`);assert.equal(r.status(),200);const bytes=await r.body();if(name)fs.writeFileSync(path.join(out,name+'.pdf'),bytes);return sha(bytes);};
   for(const key of ['cancel','revoke','reissueSource','replaceSource']) {const hash=await pdf(m[key].id,key+'-before');if(!m[key].hash)m[key].hash=hash;else assert.equal(hash,m[key].hash); }save();
   const oldSignatures=await call(admin,`/api/documentos/${m.reissueSource.id}/firmas`);
   const emisor=await request.newContext();await call(emisor,'/api/auth/login','POST',credentials('Emisor'));
   const lotBefore=await call(emisor,`/api/documentos/lotes/${previous.lot}`);
   const validate=async(doc,state)=>{
    const record=await call(admin,`/api/documentos/${doc.id}`);
    const token=sql(`SELECT TokenQr FROM EmisionDocumento WHERE DocumentoId=${Number(doc.id)};`);
    const byQr=await call(anon,'/api/validacion/documentos/'+token),byCode=await call(anon,'/api/validacion/codigos/'+record.codigoValidacion);
    assert.equal(byQr.estado,state);assert.deepEqual(byQr,byCode);assert.equal(record.estado,state);
    assert(!('observacion' in byQr));assert(!('usuario' in byQr));assert.equal(byQr.esValido,state==='Vigente');
    if(['Cancelado','Revocado'].includes(state))assert(byQr.estadoCambiadoEn);
    return {token,code:record.codigoValidacion};
   };
   await page.goto(web+'/Documentos');
   if((await call(admin,`/api/documentos/${m.cancel.id}`)).estado==='Vigente') {
    await validate(m.cancel,'Vigente');
    await page.locator('#documentSearch').fill(m.cancel.folio);
    await page.locator(`[data-state="cancelar"][data-document="${m.cancel.id}"]`).click();
    await page.locator('#documentStateReason').selectOption('ErrorDatos');await page.locator('#documentStateObservation').fill('QA observación administrativa reservada');await page.locator('#documentStateConfirmed').check();
    await page.screenshot({path:path.join(out,'cancelacion-modal.png'),fullPage:true});
    const response=page.waitForResponse(r=>r.url().endsWith(`/api/documentos/${m.cancel.id}/cancelar`)&&r.request().method()==='POST');
    await page.locator('#confirmDocumentState').evaluate(b=>{b.click();b.click();});assert.equal((await response).status(),200);
   }
   const cancelCodes=await validate(m.cancel,'Cancelado');
   await call(admin,`/api/documentos/${m.cancel.id}/cancelar`,'POST',{motivo:'ErrorDatos',confirmado:true},409);
   const revokeBody={motivo:'SolicitudAdministrativa',observacion:'QA retiro posterior de autorización',confirmado:true};
   if((await call(admin,`/api/documentos/${m.revoke.id}`)).estado==='Vigente') {
    await validate(m.revoke,'Vigente');
    const responses=await Promise.all([1,2].map(()=>admin.post(api+`/api/documentos/${m.revoke.id}/revocar`,{headers,data:revokeBody})));
    assert.deepEqual(responses.map(x=>x.status()).sort(),[200,409]);checks+=2;
   }
   await validate(m.revoke,'Revocado');
   await call(admin,`/api/documentos/${m.revoke.id}/revocar`,'POST',revokeBody,409);
   // QR real y código manual en la Web pública sin cookie administrativa.
   const publicContext=await browser.newContext(),publicPage=await publicContext.newPage();
   await publicPage.goto(web+'/Validacion/Documento/'+cancelCodes.token);await publicPage.getByText('Documento cancelado',{exact:true}).waitFor();
   await publicPage.goto(web+'/Validacion');await publicPage.locator('#codigoDocumento').fill(cancelCodes.code);await publicPage.locator('form.validation-form button[type="submit"]').click();await publicPage.getByText('Documento cancelado',{exact:true}).waitFor();
   await publicPage.screenshot({path:path.join(out,'validacion-cancelado.png'),fullPage:true});await publicContext.close();
   // Reemisión mediante la interfaz, usando la nueva publicación con el firmante actualizado.
   if(!m.reissued) {
    await page.goto(web+'/Documentos');await page.locator('#documentSearch').fill(m.reissueSource.folio);await page.locator(`[data-reissue="${m.reissueSource.id}"]`).click();
    await page.locator('#publicationSelect').selectOption(String(previous.pubB));
    await page.locator('[data-variable-key="NOMBRE"]').fill('QA reemisión corregida septiembre');
    await page.locator('#reissueReason').selectOption('ErrorDatos');await page.locator('#reissueConfirmed').check();
    const response=page.waitForResponse(r=>r.url().endsWith(`/api/documentos/${m.reissueSource.id}/reemision/confirmar`)&&r.request().method()==='POST');
    await page.locator('#generateDocumentButton').click();const r=await response;assert.equal(r.status(),201);const d=await r.json();m.reissued={id:d.id,folio:d.folio};save();
   }
   assert.notEqual(m.reissued.folio,m.reissueSource.folio);await validate(m.reissued,'Vigente');
   const newSignatures=await call(admin,`/api/documentos/${m.reissued.id}/firmas`);assert.equal(newSignatures[0].versionPersona,2);assert.equal(oldSignatures[0].versionPersona,1);
   assert.deepEqual(await call(admin,`/api/documentos/${m.reissueSource.id}/firmas`),oldSignatures);
   await pdf(m.reissued.id,'reemision');
   const countBefore=Number(sql('SELECT COUNT(*) FROM Documento;'));
   await page.goto(web+'/Documentos');await page.waitForFunction(()=>!!window.DocumentoRenderer);
   const replacement={idempotencia:m.replacementKey||crypto.randomUUID(),publicacionPlantillaId:previous.pubB,valores:{NOMBRE:'QA sustituto coordinado'},cancelarOriginal:true,motivo:'Sustitucion',observacion:'QA sustitución atómica',confirmado:true};
   m.replacementKey=replacement.idempotencia;save();
   if(!m.replaced) {
    const preparedResults=await Promise.all([1,2].map(()=>call(admin,`/api/documentos/${m.replaceSource.id}/reemision/preparar`,'POST',replacement)));
    assert.equal(preparedResults[0].preparado.preparacionId,preparedResults[1].preparado.preparacionId);
    const p=preparedResults[0];
    await call(admin,`/api/documentos/${m.replaceSource.id}/reemision/preparar`,'POST',{...replacement,valores:{NOMBRE:'otro'}},409);
    await call(admin,`/api/documentos/${m.replaceSource.id}/reemision/confirmar`,'POST',{idempotencia:p.idempotencia,preparacionId:p.preparado.preparacionId,pdfBase64:'invalid'},400);
    assert.equal(Number(sql('SELECT COUNT(*) FROM Documento;')),countBefore);await validate(m.replaceSource,'Vigente');
    const pdfBase64=await page.evaluate(p=>window.DocumentoRenderer.renderPdf(p),p.preparado);
    const confirm={idempotencia:p.idempotencia,preparacionId:p.preparado.preparacionId,pdfBase64};
    const results=await Promise.all([1,2].map(()=>call(admin,`/api/documentos/${m.replaceSource.id}/reemision/confirmar`,'POST',confirm,201)));
    assert.equal(results[0].id,results[1].id);m.replaced={id:results[0].id,folio:results[0].folio};save();
    assert.equal(Number(sql('SELECT COUNT(*) FROM Documento;')),countBefore+1);
   }
   const retry=await call(admin,`/api/documentos/${m.replaceSource.id}/reemision/confirmar`,'POST',{idempotencia:m.replacementKey,preparacionId:crypto.randomUUID(),pdfBase64:'retry-without-render'},201);assert.equal(retry.id,m.replaced.id);
   await call(admin,`/api/documentos/${m.replaceSource.id}/reemision/preparar`,'POST',{...replacement,idempotencia:crypto.randomUUID()},409);
   await validate(m.replaceSource,'Cancelado');await validate(m.replaced,'Vigente');await pdf(m.replaced.id,'sustituto');
   const codes=sql(`SELECT COUNT(DISTINCT Folio),COUNT(DISTINCT TokenQr),COUNT(DISTINCT CodigoValidacion) FROM EmisionDocumento WHERE DocumentoId IN (${m.reissueSource.id},${m.reissued.id},${m.replaceSource.id},${m.replaced.id});`);assert.equal(codes,'4\t4\t4');
   for(const [key,state] of [['cancel','Cancelado'],['revoke','Revocado'],['replaceSource','Cancelado']]) {
    assert.equal(await pdf(m[key].id,key+'-after'),m[key].hash);
    const history=await call(admin,`/api/documentos/${m[key].id}/historial`);assert.equal(history.eventos.filter(x=>x.tipo===state).length,1);
    assert.equal(sql(`SELECT COUNT(*) FROM DocumentoEstadoHistorial WHERE DocumentoId=${m[key].id};`),'1');
   }
   assert.equal(await pdf(m.reissueSource.id,'original-reemitido-after'),m.reissueSource.hash);
   assert.equal(sql(`SELECT TipoRelacion FROM DocumentoRelacion WHERE DocumentoOrigenId=${m.reissueSource.id};`),'Reemite');
   assert.equal(sql(`SELECT TipoRelacion FROM DocumentoRelacion WHERE DocumentoOrigenId=${m.replaceSource.id};`),'Sustituye');
   const replacementHistory=await call(admin,`/api/documentos/${m.replaced.id}/historial`);
   assert(replacementHistory.eventos.some(x=>x.tipo==='Sustituye'&&x.motivo==='Sustitución'&&x.usuario&&x.observacion));
   assert.equal(sql('SELECT COUNT(*) FROM ReemisionSolicitud WHERE DocumentoDestinoId IS NOT NULL AND PreparacionJson IS NOT NULL;'),'0');
   const lotAfter=await call(emisor,`/api/documentos/lotes/${previous.lot}`);assert.deepEqual(lotAfter,lotBefore);
   const zip=await emisor.get(api+`/api/documentos/lotes/${previous.lot}/pdfs.zip`);assert.equal(zip.status(),200);fs.writeFileSync(path.join(out,'lote-historico.zip'),await zip.body());await emisor.dispose();
   // Estados terminales, motivos, confirmación y permisos.
   const valid=previous.documentB.id;
   for(const data of [{motivo:'',confirmado:true},{motivo:'Otro',observacion:' ',confirmado:true},{motivo:'NoExiste',confirmado:true},{motivo:'ErrorDatos',confirmado:false}])await call(admin,`/api/documentos/${valid}/cancelar`,'POST',data,400);
   await call(admin,'/api/documentos/999999999/cancelar','POST',{motivo:'ErrorDatos',confirmado:true},404);
   for(const role of ['Anonimo','Disenador','Consulta','Emisor']) {
    const client=await request.newContext();try{
     if(role!=='Anonimo')await call(client,'/api/auth/login','POST',credentials(role));const expected=role==='Anonimo'?401:403;
     for(const endpoint of ['cancelar','revocar','reemision/preparar','reemision/confirmar'])await call(client,`/api/documentos/${valid}/${endpoint}`,'POST',{},expected);
     if(['Consulta','Emisor'].includes(role)){for(const id of [m.cancel.id,m.replaced.id]){const h=await call(client,`/api/documentos/${id}/historial`);assert(h.eventos.every(x=>!x.observacion&&!x.usuario));}}
    }finally{await client.dispose();}
   }
   assert(Number(sql("SELECT COUNT(*) FROM Bitacora WHERE Accion='CicloVidaIntentoFallido';"))>0);
   // Un solo documento QA vencido para probar la política sin alterar fechas de documentos existentes.
   if(!m.expired){const p=await call(admin,'/api/documentos/preparar','POST',{publicacionPlantillaId:previous.pubB,valores:{NOMBRE:'QA vencido ciclo de vida'},venceEl:'2026-01-01T00:00:00Z'});const pdfBase64=await page.evaluate(p=>window.DocumentoRenderer.renderPdf(p),p);const d=await call(admin,'/api/documentos/generar','POST',{preparacionId:p.preparacionId,pdfBase64},201);m.expired={id:d.id,folio:d.folio};save();}
   await validate(m.expired,'Vencido');for(const action of ['cancelar','revocar'])await call(admin,`/api/documentos/${m.expired.id}/${action}`,'POST',{motivo:'ErrorDatos',confirmado:true},409);
   await page.reload();await page.locator('#documentSearch').fill(m.replaceSource.folio);await page.locator(`[data-history="${m.replaceSource.id}"]`).click();await page.locator('#documentHistoryModal.show').waitFor();await page.waitForTimeout(400);await page.screenshot({path:path.join(out,'historial-sustitucion.png'),fullPage:true});
   assert.deepEqual(errors,[]);m.checks=checks;save();console.log(JSON.stringify({checks,cancel:m.cancel,revoke:m.revoke,reissued:m.reissued,replaced:m.replaced,expired:m.expired,pdf:'Hashes originales idénticos',idempotencia:'OK',lote:'Sin cambios',observacionesPublicas:'No expuestas'}));
  }finally{await anon.dispose();}
 }finally{await browser.close();}
})().catch(e=>{console.error(e.message);process.exitCode=1;});
