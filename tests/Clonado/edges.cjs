const h=require('../Oficios/helpers.cjs'),{request,chromium}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright'),crypto=require('node:crypto');
const base='http://localhost:5158',webBase='http://localhost:5188',db='sistema_documentos_lotes_qa_20260929',headers={'X-SistemaDocs-Request':'1'};
const qa=h.path.resolve(h.out,'../2026-09-29-lotes-background'),file=h.path.join(h.out,'clonado-manifest.json'),m=JSON.parse(h.fs.readFileSync(file)),save=()=>h.save('clonado-manifest.json',m);
const env={ConnectionStrings__DefaultConnection:h.connection.replace(/database=[^;]+/i,'database='+db),Storage__RootPath:h.path.join(qa,'storage'),DataProtection__KeysPath:h.path.join(qa,'keys'),DataProtection__ProtectionMode:'Dpapi',Documentos__PublicBaseUrl:webBase,Cors__AllowedOrigins__0:webBase};
(async()=>{let api,web,b;const clients=[];let checks=0;try{
 api=await h.start('api',5158,env,'clonado-edges-api');web=await h.start('web',5188,{Api__BaseUrl:base,DataProtection__KeysPath:env.DataProtection__KeysPath,DataProtection__ProtectionMode:'Dpapi'},'clonado-edges-web');await api.ready();await web.ready();
 const c=await request.newContext();clients.push(c);const anon=await request.newContext();clients.push(anon);
 const ok=(v,label)=>{if(!v)console.error('Fallo: '+label);h.assert(v,label);checks++;};
 const call=async(route,data,expected=200,client=c,method)=>{const r=await client.fetch(base+route,{method:method||(data===undefined?'GET':'POST'),headers,data,timeout:180000});if(r.status()!==expected)h.save('clonado-edge-http-private.json',{route,status:r.status(),body:await r.text()});ok(r.status()===expected,'HTTP '+route.replace(/\d+/g,'id'));return r.status()===204?null:r.json();};
 await call('/api/auth/login',h.credentials('Admin'));
 const first=m.clones[0],published=await call(`/api/plantillas/${first.id}/versiones/4`),source=await call(`/api/plantillas/${first.id}/versiones/4/diseno`);
 const initialHash=crypto.createHash('sha256').update(JSON.stringify(source)).digest('hex');
 for(const[client,status]of [[anon,401]])await call(`/api/plantillas/${first.id}/versiones/1/restaurar`,{ultimaVersionEsperada:5,disenoRecursoEsperadoId:published.disenoRecursoId,motivo:'QA'},status,client);
 await call(`/api/plantillas/${first.id}/versiones/4/clonar`,{nombre:'No guardar',disenoRecursoEsperadoId:published.disenoRecursoId+99999},409);
 await call('/api/firmantes/cambio-masivo',{...m.bulk.body,confirmado:false},400);
 await call('/api/firmantes/cambio-masivo',{...m.bulk.body,cantidadConfirmada:11},400);
 // Missing reference must be rejected before creating a visible clone.
 if(!m.broken){const t=await call('/api/plantillas',{nombre:'QA Referencia faltante',descripcion:'Prueba controlada'},201);m.broken=t.id;save();const d=structuredClone(source);
    const walk=items=>{for(const o of items||[]){if(o.data?.kind==='firmante')o.data.firmaId=922337203685;else walk(o.objects);}};walk(d.canvas.objects);
    await call(`/api/plantillas/${t.id}/versiones`,{numero:1,tipoDocumentoId:published.tipoDocumentoId,institucionVersionId:published.institucionVersionId,anchoPt:d.pageWidth,altoPt:d.pageHeight,diseno:d,variables:published.variables.map(v=>({variableId:v.id,obligatoria:v.obligatoria,valorPredeterminado:v.valorPredeterminado})),notasCambio:'QA faltante'},201);}
 const broken=await call(`/api/plantillas/${m.broken}/versiones/1`),count=h.sql('SELECT COUNT(*) FROM Plantilla',db);
 await call(`/api/plantillas/${m.broken}/versiones/1/clonar`,{nombre:'No debe existir clon incompleto',disenoRecursoEsperadoId:broken.disenoRecursoId},409);ok(h.sql('SELECT COUNT(*) FROM Plantilla',db)===count,'Sin clon parcial ante recurso faltante');
 const missing=h.path.resolve(env.Storage__RootPath,broken.disenoRecurso.uri),hold=missing+'.qa-hold';
 h.assert(missing.startsWith(h.path.resolve(env.Storage__RootPath)+h.path.sep)&&h.fs.existsSync(missing)&&!h.fs.existsSync(hold));
 h.fs.renameSync(missing,hold);
 try { await call(`/api/plantillas/${m.broken}/versiones/1/clonar`,{nombre:'No clonar archivo ausente',disenoRecursoEsperadoId:broken.disenoRecursoId},409); }
 finally { h.fs.renameSync(hold,missing); }
 b=await chromium.launch({channel:'chrome',headless:true});const ctx=await b.newContext({viewport:{width:1440,height:1000}}),page=await ctx.newPage();const errors=[];page.on('pageerror',e=>errors.push(e.message));
 await page.goto(webBase+'/Cuenta/Login');await page.locator('#Email').fill(h.credentials('Disenador').email);await page.locator('#Password').fill(h.credentials('Disenador').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL(webBase+'/');
 if(!m.uiClone){await page.goto(webBase+`/Plantillas?plantilla=${first.id}&version=4`);await page.waitForFunction(()=>SistemaDocumentosPlantillasApi.isReady&&document.querySelector('#templatePersistenceBadge').textContent.includes('v4'));
    await page.locator('#templateHistory').click();await page.locator('[data-evolution="clonar"][data-number="4"]').click();await page.locator('#templateEvolutionForm').waitFor({state:'visible'});
    await page.locator('#templateEvolutionValue').fill('QA <img onerror="alert(1)"> Copia visual');
    const response=page.waitForResponse(r=>r.url().endsWith('/versiones/4/clonar')&&r.request().method()==='POST');await page.locator('#templateEvolutionSubmit').click();const r=await response;ok(r.status()===201,'Diseñador clona desde modal Web');m.uiClone=(await r.json()).plantillaId;save();}
 await page.goto(webBase+`/Plantillas?plantilla=${m.uiClone}&version=1`);await page.waitForFunction(()=>SistemaDocumentosPlantillasApi.isReady&&document.querySelector('#templatePersistenceBadge').textContent.includes('v1'));
 ok((await page.locator('#templatePersistenceBadge').textContent()).includes('<img onerror='),'Nombre literal, no HTML');ok(await page.locator('#templatePersistenceBadge img').count()===0,'Nombre sin ejecución HTML');
 // Moderate visual edit of the independent draft; do not change original historical pixels.
 if(!m.uiEdited){const original=await call(`/api/plantillas/${m.uiClone}/versiones/1/diseno`);original.canvas.objects.unshift({type:'Text',text:'EDICIÓN INDEPENDIENTE QA',left:28,top:28,fontFamily:'Arial',fontSize:13,fill:'#9f1239'});
    await call(`/api/plantillas/${m.uiClone}/versiones/1/diseno`,{diseno:original},200,c,'PUT');m.uiEdited=true;save();}
 ok(crypto.createHash('sha256').update(JSON.stringify(await call(`/api/plantillas/${first.id}/versiones/4/diseno`))).digest('hex')===initialHash,'Modificar clon no altera original');
 // Restore via real Web UI: draft v1 -> v2 -> v3, then v4 copying v1.
 if(!m.uiRestored){const v=await call(`/api/plantillas/${m.uiClone}/versiones/1`),d=await call(`/api/plantillas/${m.uiClone}/versiones/1/diseno`),history=await call(`/api/plantillas/${m.uiClone}/versiones`);
    for(const n of [2,3])if(!history.some(x=>x.numero===n))await call(`/api/plantillas/${m.uiClone}/versiones`,{numero:n,tipoDocumentoId:v.tipoDocumentoId,institucionVersionId:v.institucionVersionId,anchoPt:v.anchoPt,altoPt:v.altoPt,diseno:d,variables:v.variables.map(x=>({variableId:x.id,obligatoria:x.obligatoria,valorPredeterminado:x.valorPredeterminado})),notasCambio:'QA Web '+n},201);
    await page.reload();await page.waitForFunction(()=>SistemaDocumentosPlantillasApi.isReady&&document.querySelector('#templatePersistenceBadge').textContent.includes('v1'));await page.locator('#templateHistory').click();await page.locator('[data-evolution="restaurar"][data-number="1"]').click();await page.locator('#templateEvolutionValue').fill('QA restaura desde UI sin publicar');
    const response=page.waitForResponse(r=>r.url().endsWith('/versiones/1/restaurar')&&r.request().method()==='POST');await page.locator('#templateEvolutionSubmit').click();ok((await response).status()===201,'Restauración UI');m.uiRestored=true;save();}
 // Official lifecycle still uses the same renderer and independent data, in QA only.
 m.lifecycle??={};
 for(const[kind,original,cancelOriginal]of [['reemitir',m.documentClones[0],false],['sustituir',m.documentClones[1],true]]){
    const op=m.lifecycle[kind]??={key:crypto.randomUUID()};save();
    if(!op.id){const originalData=await call('/api/documentos/'+original.id),baseData=await call(`/api/documentos/${original.id}/usar-como-base`,{});
        const values=Object.fromEntries(originalData.datos.map(x=>[x.clave,x.valor]));Object.assign(values,{NOMBRE:'Ciclo QA Clonado '+kind,CURSO:'Curso lifecycle QA',FECHA:'2026-10-05'});
        const p=await call(`/api/documentos/${original.id}/reemision/preparar`,{idempotencia:op.key,publicacionPlantillaId:baseData.publicacionPlantillaId,valores:values,cancelarOriginal:cancelOriginal,motivo:'Sustitucion',observacion:'QA aislada de clonado',confirmado:true});
        const result=await call(`/api/documentos/${original.id}/reemision/confirmar`,{idempotencia:op.key,preparacionId:p.preparado.preparacionId},201);op.id=result.id;op.folio=result.folio;save();
        ok((await call(`/api/documentos/${original.id}/reemision/confirmar`,{idempotencia:op.key,preparacionId:p.preparado.preparacionId},201)).id===op.id,'Lifecycle idempotente');
    }
    ok((await call('/api/documentos/'+original.id)).estado===(cancelOriginal?'Cancelado':'Vigente'),'Lifecycle estado coherente');
    const pdf=await c.get(base+`/api/documentos/${op.id}/pdf`);ok(pdf.status()===200,'Sucesor PDF server-side');h.fs.writeFileSync(h.path.join(h.out,'clonado-'+kind+'.pdf'),await pdf.body());
 }
 // Real administrator confirmation in bulk UI, one independent source draft only.
 await ctx.request.post(base+'/api/auth/logout',{headers});await page.goto(webBase+'/Cuenta/Login');await page.locator('#Email').fill(h.credentials('Admin').email);await page.locator('#Password').fill(h.credentials('Admin').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL(webBase+'/');
 if(!m.uiBulk){
    const old=JSON.parse(h.fs.readFileSync(h.path.join(h.out,'../2026-10-02-oficios/oficio-manifest.json')));
    await page.goto(webBase+'/Firmantes/CambioMasivo');await page.locator('#bulkNewSignature option[value="'+m.signatureB+'"]').waitFor({state:'attached'});await page.locator('#bulkOldSigner').selectOption(String(old.signer));await page.locator('#bulkNewSignature').selectOption(String(m.signatureB));await page.locator('#bulkName').fill('QA Clonado visual fuente');await page.locator('#bulkPreview').click();await page.locator('[data-bulk-row]').waitFor();
    await page.locator('#bulkReason').fill('QA confirma impacto desde interfaz administrativa');await page.locator('#bulkConfirmCount').fill('1');await page.locator('#bulkConfirmed').check();
    const response=page.waitForResponse(r=>r.url()===base+'/api/firmantes/cambio-masivo'&&r.request().method()==='POST');await page.locator('#bulkApply').click();const r=await response;ok(r.status()===200,'Cambio masivo UI');const results=await r.json();ok(results.length===1&&results[0].estado==='Actualizada','UI crea un borrador B');m.uiBulk=true;save();await page.locator('#bulkSignerResults a').waitFor();
    await page.screenshot({path:h.path.join(h.out,'clonado-bulk-confirmed.png'),fullPage:true});
 }
 // Inactive target: cannot prepare future configuration, and restored historical reference remains only a draft.
 if(!m.expiredSignature){const signer=await call('/api/firmantes',{nombre:'Titular vencido QA Clonado',apellidoPaterno:null,apellidoMaterno:null,tratamiento:null,institucionVersionId:published.institucionVersionId,cargo:'Responsable QA',inicio:'2026-01-01',fin:'2026-09-01'});
    const files=h.path.resolve(h.out,'../2026-09-21-firmantes');const r=await c.post(base+`/api/firmantes/${signer.id}/firmas`,{headers,multipart:{archivo:{name:'firma-qa.png',mimeType:'image/png',buffer:h.fs.readFileSync(h.path.join(files,'firma-qa-2.png'))}}});ok(r.status()===200,'Firma histórica QA cargada');m.expiredSignature=(await r.json()).id;save();}
 await call('/api/firmantes/cambio-masivo/preview',{firmanteAnteriorId:m.bulk.body.firmanteAnteriorId,firmaNuevaId:m.expiredSignature},409);
 if(!m.inactiveTemplate){const t=await call('/api/plantillas',{nombre:'QA Restauración firma vencida',descripcion:'No publicable'},201);m.inactiveTemplate=t.id;save();const d=structuredClone(source);
    const walk=items=>{for(const o of items||[]){if(o.data?.kind==='firmante'){o.data.firmaId=m.expiredSignature;o.data.mostrarSello=false;}else walk(o.objects);}};walk(d.canvas.objects);
    await call(`/api/plantillas/${t.id}/versiones`,{numero:1,tipoDocumentoId:published.tipoDocumentoId,institucionVersionId:published.institucionVersionId,anchoPt:d.pageWidth,altoPt:d.pageHeight,diseno:d,variables:published.variables.map(v=>({variableId:v.id,obligatoria:v.obligatoria,valorPredeterminado:v.valorPredeterminado})),notasCambio:'Referencia histórica QA'},201);}
 if(!m.inactiveRestored){const v=await call(`/api/plantillas/${m.inactiveTemplate}/versiones/1`);await call(`/api/plantillas/${m.inactiveTemplate}/versiones/1/restaurar`,{ultimaVersionEsperada:1,disenoRecursoEsperadoId:v.disenoRecursoId,motivo:'QA conserva firma antigua sin reactivarla'},201);m.inactiveRestored=true;save();}
 await call(`/api/plantillas/${m.inactiveTemplate}/versiones/2/publicar`,{},409);
 // Local timing samples, one independent clone and restore (no document emission).
 if(!m.timings){const start=Date.now(),v=await call(`/api/plantillas/${first.id}/versiones/4/clonar`,{nombre:'QA medición clonado',disenoRecursoEsperadoId:published.disenoRecursoId},201),cloneMs=Date.now()-start;
    const restoreStart=Date.now();await call(`/api/plantillas/${v.plantillaId}/versiones/1/restaurar`,{ultimaVersionEsperada:1,disenoRecursoEsperadoId:v.disenoRecursoId,motivo:'QA medición restauración'},201);m.timings={cloneMs,restoreMs:Date.now()-restoreStart};save();}
 ok(errors.length===0,'Modales sin errores JavaScript');
 const eventId=h.sql("SELECT Id FROM Bitacora WHERE Accion='PlantillaVersionRestaurada' ORDER BY Id DESC LIMIT 1",db);
 const detail=await call('/api/auditoria/Bitacora/'+eventId);ok(JSON.stringify(detail).includes('Motivo')&&!JSON.stringify(detail).includes('Huella'),'Auditoría con motivo sanitizado sin fingerprint');
 await page.screenshot({path:h.path.join(h.out,'clonado-ui-restore.png'),fullPage:true});
 h.save('clonado-edges-result.json',{checks,designerCloneUi:true,restoreUi:true,bulkUi:true,xssLiteralName:true,missingResource:true,noPartialClone:true,independentEdit:true,lifecycle:true,inactiveSignerRejected:true,timings:m.timings});console.log(JSON.stringify({checks,ui:true,lifecycle:true,missingResource:true}));
}finally{await b?.close();for(const c of clients)await c.dispose();await web?.stop();await api?.stop();}})().catch(e=>{h.save('clonado-edges-error-private.json',{name:e.name,message:e.message,stack:String(e.stack).split('\n').slice(0,5)});h.reportFailure(e);});
