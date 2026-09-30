// Cierre sin nuevas emisiones: QR Web anónimo, PDF por rol y privacidad de auditoría.
const {fs,path,assert,out,sql,credentials,save,start}=require('../Produccion/helpers.cjs');
const {chromium,request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const m=JSON.parse(fs.readFileSync(path.join(out,'fidelity-manifest.json'))),doc=m.documents[0],apiUrl='http://localhost:5139',webUrl='http://localhost:5161';
(async()=>{const api=await start('api',5139,{},'final-renderer-api'),web=await start('web',5161,{},'final-renderer-web');let browser;let checks=0;const ok=x=>{assert(x);checks++;};try{
 await api.ready();await web.ready();browser=await chromium.launch({channel:'chrome',headless:true});const anon=await browser.newContext({viewport:{width:1440,height:1100}}),page=await anon.newPage();const consoleErrors=[];page.on('console',x=>{if(x.type()==='error')consoleErrors.push(x.text());});page.on('requestfailed',r=>consoleErrors.push({url:r.url(),failure:r.failure()}));
 ok((await page.goto(doc.prepared.urlValidacion)).status()===200);ok((await page.locator('body').innerText()).includes('Documento válido'));await page.screenshot({path:path.join(out,'qr-publico-servidor.png'),fullPage:true});
 ok((await page.goto(webUrl+'/Validacion')).status()===200);await page.locator('#codigoDocumento').fill(doc.prepared.codigoValidacion);
 save('manual-form-observed.json',await page.locator('form.validation-form').evaluate(f=>({action:f.action,valid:f.checkValidity(),codeLength:f.querySelector('#codigoDocumento').value.length,fields:Array.from(f.elements).map(e=>({name:e.name,type:e.type}))})));
 let manual;try{[manual]=await Promise.all([page.waitForResponse(r=>r.request().method()==='POST'&&r.url().startsWith(webUrl+'/Validacion'),{timeout:10000}),page.locator('#codigoDocumento').press('Enter')]);}catch(e){save('manual-console-observed.json',consoleErrors);await page.screenshot({path:path.join(out,'manual-web-error.png')});throw e;}
 await page.waitForLoadState('networkidle');save('manual-web-observed.json',{status:manual.status(),text:await page.locator('body').innerText()});
 ok(manual.status()===200);ok((await page.locator('body').innerText()).includes('Documento válido'));
 await page.goto(webUrl+'/Validacion');await page.locator('#codigoDocumento').fill(doc.prepared.codigoValidacion);
 await Promise.all([page.waitForResponse(r=>r.request().method()==='POST'&&r.url()===webUrl+'/Validacion'),page.locator('form.validation-form button[type=submit]').click()]);await page.waitForLoadState('networkidle');ok((await page.locator('body').innerText()).includes('Documento válido'));
 for(const role of ['Anonimo','Disenador','Consulta','Emisor','Admin']){const c=await request.newContext();if(role!=='Anonimo')ok((await c.post(apiUrl+'/api/auth/login',{data:credentials(role)})).status()===200);
  ok((await c.post(apiUrl+'/api/documentos/generar',{headers:{'X-SistemaDocs-Request':'1'},data:{preparacionId:'00000000-0000-0000-0000-000000000000'}})).status()===(role==='Anonimo'?401:['Disenador','Consulta'].includes(role)?403:404));
  ok((await c.get(apiUrl+`/api/documentos/${doc.id}/pdf`)).status()===(role==='Anonimo'?401:role==='Disenador'?403:200));await c.dispose();}
 const admin=await request.newContext();await admin.post(apiUrl+'/api/auth/login',{data:credentials('Admin')});const status=await (await admin.get(apiUrl+'/api/configuracion/diagnostico')).json();ok(status.rendering.available);ok(!/ExecutablePath|RootPath|\\Users\\|password|TokenQr/i.test(JSON.stringify(status)));
 const audit=sql(`SELECT DatosNuevos FROM Bitacora WHERE Accion='DocumentoRenderizadoServidor' AND EntidadId='${Number(doc.id)}'`);ok(audit.includes('Playwright 1.63.0'));ok(!audit.includes(doc.prepared.codigoValidacion)&&!audit.includes(doc.prepared.urlValidacion));
 save('final-web-result.json',{checks,anonymousQrWeb:true,manualWeb:true,roles:'401/403/404/200 correctos',auditEngineVersion:true,diagnosticsSanitized:true});console.log(JSON.stringify({checks,anonymousQrWeb:true,manualWeb:true}));
 }finally{if(browser)await browser.close();await api.stop();await web.stop();}})().catch(require('../Produccion/helpers.cjs').reportFailure);
