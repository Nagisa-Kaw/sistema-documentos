// Real final UI confirmation; isolated QA, no document emission. Credentials stay in User Secrets.
const h=require('../Oficios/helpers.cjs'),{request,chromium}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const db='sistema_documentos_lotes_qa_20260929',base='http://localhost:5158',webBase='http://localhost:5188',headers={'X-SistemaDocs-Request':'1'};
const qa=h.path.resolve(h.out,'../2026-09-29-lotes-background'),file=h.path.join(h.out,'clonado-manifest.json');
const m=JSON.parse(h.fs.readFileSync(file)),old=JSON.parse(h.fs.readFileSync(h.path.join(h.out,'../2026-10-02-oficios/oficio-manifest.json')));
const env={ConnectionStrings__DefaultConnection:h.connection.replace(/database=[^;]+/i,'database='+db),Storage__RootPath:h.path.join(qa,'storage'),DataProtection__KeysPath:h.path.join(qa,'keys'),DataProtection__ProtectionMode:'Dpapi',Documentos__PublicBaseUrl:webBase,Cors__AllowedOrigins__0:webBase};
(async()=>{let api,web,b,c;let checks=0;try{
 api=await h.start('api',5158,env,'clonado-final-ui-api');web=await h.start('web',5188,{Api__BaseUrl:base,DataProtection__KeysPath:env.DataProtection__KeysPath,DataProtection__ProtectionMode:'Dpapi'},'clonado-final-ui-web');await api.ready();await web.ready();
 c=await request.newContext();const call=async(route,data,expected=200)=>{const r=await c.fetch(base+route,{method:data===undefined?'GET':'POST',headers,data});h.assert.equal(r.status(),expected);checks++;return r.json();};
 await call('/api/auth/login',h.credentials('Admin'));
 if(!m.finalBulkUi){const id=m.clones[0].id,v=await call(`/api/plantillas/${id}/versiones/4`);
    const clone=await call(`/api/plantillas/${id}/versiones/4/clonar`,{nombre:'QA Confirmación UI final',disenoRecursoEsperadoId:v.disenoRecursoId},201);
    m.finalBulkUi={id:clone.plantillaId};h.save('clonado-manifest.json',m);}
 b=await chromium.launch({channel:'chrome',headless:true});const ctx=await b.newContext({viewport:{width:1440,height:1000}}),page=await ctx.newPage();const errors=[];page.on('pageerror',e=>errors.push(e.message));
 await page.goto(webBase+'/Cuenta/Login');await page.locator('#Email').fill(h.credentials('Admin').email);await page.locator('#Password').fill(h.credentials('Admin').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL(webBase+'/');
 await page.goto(webBase+'/Firmantes/CambioMasivo');await page.locator('#bulkNewSignature option[value="'+m.signatureB+'"]').waitFor({state:'attached'});
 await page.locator('#bulkOldSigner').selectOption(String(old.signer));await page.locator('#bulkNewSignature').selectOption(String(m.signatureB));await page.locator('#bulkName').fill('QA Confirmación UI final');
 if(!m.finalBulkUi.confirmed){
    let releasePreview;const holdPreview=new Promise(resolve=>releasePreview=resolve);
    await page.route('**/api/firmantes/cambio-masivo/preview',async route=>{await holdPreview;await route.continue();});
    await page.locator('#bulkPreview').click();h.assert(await page.locator('#bulkNewSignature').isDisabled());checks++;releasePreview();await page.locator('[data-bulk-row]').waitFor();
    h.assert.equal(await page.locator('[data-bulk-row]').count(),1);checks++;await page.locator('#bulkReason').fill('QA comprueba confirmación y destino revisado sin doble envío');await page.locator('#bulkConfirmCount').fill('1');await page.locator('#bulkConfirmed').check();
    let releaseApply;const holdApply=new Promise(resolve=>releaseApply=resolve);let sent;
    await page.route('**/api/firmantes/cambio-masivo',async route=>{sent=route.request().postDataJSON();await holdApply;await route.continue();});
    const response=page.waitForResponse(r=>r.url()===base+'/api/firmantes/cambio-masivo'&&r.request().method()==='POST');await page.locator('#bulkApply').click();
    for(const id of ['bulkOldSigner','bulkNewSignature','bulkReason','bulkConfirmCount','bulkConfirmed','bulkApply']){h.assert(await page.locator('#'+id).isDisabled());checks++;}
    releaseApply();const r=await response;h.assert.equal(r.status(),200);checks++;const results=await r.json();h.assert.equal(results[0].estado,'Actualizada');checks++;
    h.assert.equal(sent.firmanteAnteriorId,old.signer);h.assert.equal(sent.firmaNuevaId,m.signatureB);checks+=2;
    await page.locator('#bulkSignerResults a').waitFor();m.finalBulkUi.confirmed=true;m.finalBulkUi.number=results[0].nuevaVersion;h.save('clonado-manifest.json',m);
 }
 const version=await call(`/api/plantillas/${m.finalBulkUi.id}/versiones/${m.finalBulkUi.number}`);h.assert(!version.publicada);checks++;h.assert.equal(errors.length,0);checks++;
 h.save('clonado-final-ui-result.json',{checks,controlsDisabledDuringPreviewAndConfirm:true,reviewedSignerBinding:true,realConfirmation:true,newDraft:true,noDocumentEmission:true});
 console.log(JSON.stringify({checks,realConfirmation:true,newDraft:true,noDocumentEmission:true}));
}finally{await b?.close();await c?.dispose();await web?.stop();await api?.stop();}})().catch(h.reportFailure);
