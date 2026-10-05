// All writes target isolated QA DB/storage. Private evidence and operation IDs stay outside Git.
const h=require('../Oficios/helpers.cjs'),{request,chromium}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright'),crypto=require('node:crypto');
const db='sistema_documentos_lotes_qa_20260929',base='http://localhost:5158',webBase='http://localhost:5188',headers={'X-SistemaDocs-Request':'1'};
const qa=h.path.resolve(h.out,'../2026-09-29-lotes-background'),old=h.path.resolve(h.out,'../2026-10-02-oficios');
const previous=JSON.parse(h.fs.readFileSync(h.path.join(old,'oficio-manifest.json'))),file=h.path.join(h.out,'clonado-manifest.json');
const m=h.fs.existsSync(file)?JSON.parse(h.fs.readFileSync(file)):{};const persist=()=>h.save('clonado-manifest.json',m);
const env={ConnectionStrings__DefaultConnection:h.connection.replace(/database=[^;]+/i,'database='+db),Storage__RootPath:h.path.join(qa,'storage'),
    DataProtection__KeysPath:h.path.join(qa,'keys'),DataProtection__ProtectionMode:'Dpapi',Documentos__PublicBaseUrl:webBase,Cors__AllowedOrigins__0:webBase};
const sha=v=>crypto.createHash('sha256').update(v).digest('hex');
(async()=>{let api,web,b;const clients=[];let checks=0;const timings=h.fs.existsSync(h.path.join(h.out,'clonado-result.json'))?JSON.parse(h.fs.readFileSync(h.path.join(h.out,'clonado-result.json'))).timings:{};try{
 api=await h.start('api',5158,env,'clonado-api');web=await h.start('web',5188,{Api__BaseUrl:base,DataProtection__KeysPath:env.DataProtection__KeysPath,DataProtection__ProtectionMode:'Dpapi'},'clonado-web');await api.ready();await web.ready();
 const ok=(v,label)=>{if(!v)console.error('Fallo: '+label);h.assert(v,label);checks++;};
 const roles={};for(const role of ['Admin','Emisor','Consulta','Disenador']){const c=await request.newContext();clients.push(c);h.assert.equal((await c.post(base+'/api/auth/login',{headers,data:h.credentials(role)})).status(),200);roles[role]=c;}
 const anon=await request.newContext();clients.push(anon);const c=roles.Admin;
 const call=async(route,data,expected=200,client=c,method)=>{const r=await client.fetch(base+route,{method:method||(data===undefined?'GET':'POST'),data,headers,timeout:180000});
    if(r.status()!==expected)h.save('clonado-http-error-private.json',{route,status:r.status(),body:await r.text()});ok(r.status()===expected,'HTTP '+route.replace(/\d+/g,'id'));return r.status()===204?null:r.json();};
 const version=(id,n)=>call(`/api/plantillas/${id}/versiones/${n}`),design=(id,n)=>call(`/api/plantillas/${id}/versiones/${n}/diseno`);
 const publish=async(id,n)=>{const v=await version(id,n);if(v.publicada){const row=h.sql(`SELECT Id FROM PublicacionPlantilla WHERE PlantillaVersionId=${v.id}`,db);return Number(row);}return(await call(`/api/plantillas/${id}/versiones/${n}/publicar`,{},201)).id;};
 const emit=async(publication,name,course)=>{const definition=(await call('/api/documentos/publicaciones')).find(p=>p.id===publication);
    const values=Object.fromEntries(definition.variables.filter(v=>!v.automatica).map(v=>[v.clave,v.valorPredeterminado ?? ({Booleano:true,Numero:12,Fecha:'2026-10-05'}[v.tipo] ?? 'Dato QA')]));
    Object.assign(values,{NOMBRE:name,CURSO:course,FECHA:'2026-10-05'});
    const p=await call('/api/documentos/preparar',{publicacionPlantillaId:publication,valores:values});return await call('/api/documentos/generar',{preparacionId:p.preparacionId},201);};
 if(!m.visualSource){const publications=await call('/api/documentos/publicaciones');const visual=publications.find(x=>x.plantillaId!==previous.template && x.variables.some(v=>v.clave==='NOMBRE'));
    ok(visual,'Publicación visual QA');m.visualSource={id:visual.plantillaId,number:visual.version};persist();}
 const originalVisual=await version(m.visualSource.id,m.visualSource.number),originalOficio=await version(previous.template,1);
 const visualDesign=await design(m.visualSource.id,m.visualSource.number),oficioDesign=await design(previous.template,1);
 // Use same canonical institutional binding for both editor modes to exercise one signer replacement service.
 if(!m.signatureB){const a=await call('/api/firmantes/'+previous.signer);
    m.signerB=(await call('/api/firmantes',{nombre:'Titular B QA Clonado',apellidoPaterno:null,apellidoMaterno:null,tratamiento:null,institucionVersionId:previous.institutionVersion,cargo:a.cargo,inicio:'2026-01-01',fin:null})).id;persist();
    const files=h.path.resolve(h.out,'../2026-09-21-firmantes');const r=await c.post(base+`/api/firmantes/${m.signerB}/firmas`,{headers,multipart:{archivo:{name:'firma-qa.png',mimeType:'image/png',buffer:h.fs.readFileSync(h.path.join(files,'firma-qa-2.png'))},sello:{name:'sello-qa.png',mimeType:'image/png',buffer:h.fs.readFileSync(h.path.join(files,'sello-qa.png'))}}});ok(r.status()===200,'Firma B QA');m.signatureB=(await r.json()).id;persist();}
 // Build new QA source visual with all historical visual properties, using canonical QA institution and signer A.
 if(!m.visualTemplate){const t=await call('/api/plantillas',{nombre:'QA Clonado visual fuente',descripcion:'QA aislada'},201);m.visualTemplate=t.id;persist();
    const d=structuredClone(visualDesign);const signature=oficioDesign.canvas.objects.find(o=>o.data?.kind==='firmante');
    d.canvas.objects=d.canvas.objects.filter(o=>o.data?.kind!=='firmante');d.canvas.objects.push({...structuredClone(signature),left:300,top:500});
    await call(`/api/plantillas/${t.id}/versiones`,{numero:1,tipoDocumentoId:previous.type,institucionVersionId:previous.institutionVersion,anchoPt:d.pageWidth,altoPt:d.pageHeight,diseno:d,variables:originalVisual.variables.map(v=>({variableId:v.id,obligatoria:v.obligatoria,valorPredeterminado:v.valorPredeterminado})),notasCambio:'Fuente visual QA'},201);}
 const visual=await version(m.visualTemplate,1),vd=await design(m.visualTemplate,1);
 m.clones??=[];
 for(let i=m.clones.length;i<10;i++){
    const source=i===1?originalOficio:visual,started=Date.now();
    const clone=await call(`/api/plantillas/${source.plantillaId}/versiones/${source.numero}/clonar`,{nombre:'QA Clonado '+(i===1?'Oficio':'Visual')+' '+i,disenoRecursoEsperadoId:source.disenoRecursoId},201);
    timings['clone'+i]=Date.now()-started;ok(clone.plantillaId!==source.plantillaId&&!clone.publicada&&clone.numero===1,'Nueva identidad no publicada');
    ok(JSON.stringify(await design(clone.plantillaId,1))===JSON.stringify(i===1?oficioDesign:vd),'Snapshot completo idéntico');ok(JSON.stringify(clone.variables)===JSON.stringify(source.variables),'Variables idénticas');
    m.clones.push({id:clone.plantillaId,oficio:i===1,sourceHash:sha(JSON.stringify(i===1?oficioDesign:vd))});persist();
 }
 // Security matrix on all dedicated actions.
 const sample=await version(m.clones[0].id,1),cloneBody={nombre:'No debe crearse',disenoRecursoEsperadoId:sample.disenoRecursoId};
 for(const[client,status]of [[anon,401],[roles.Consulta,403],[roles.Emisor,403]])await call(`/api/plantillas/${sample.plantillaId}/versiones/1/clonar`,cloneBody,status,client);
 for(const[client,status]of [[anon,401],[roles.Consulta,403],[roles.Emisor,403],[roles.Disenador,403]])await call('/api/firmantes/cambio-masivo/preview',{firmanteAnteriorId:previous.signer,firmaNuevaId:m.signatureB},status,client);
 for(const[client,status]of [[anon,401],[roles.Consulta,403],[roles.Disenador,403]])await call(`/api/documentos/${previous.documents[0].id}/usar-como-base`,{},status,client);
 // v1 -> v2/v3 -> v4 restoring v1, and one concurrent stale request rejected.
 for(const entry of m.clones.slice(0,2)){
    let versions=await call(`/api/plantillas/${entry.id}/versiones`);
    for(const n of [2,3])if(!versions.some(v=>v.numero===n)){
        const d=await design(entry.id,1);if(entry.oficio)d.oficio.body.ops.unshift({insert:'Cambio independiente QA v'+n+'\n'});else d.canvas.objects.unshift({type:'Text',text:'Cambio independiente QA v'+n,left:25,top:25,fontFamily:'Arial',fontSize:14,fill:'#1e3a5f'});
        await call(`/api/plantillas/${entry.id}/versiones`,{numero:n,tipoDocumentoId:previous.type,institucionVersionId:previous.institutionVersion,anchoPt:d.pageWidth,altoPt:d.pageHeight,diseno:d,variables:(await version(entry.id,1)).variables.map(v=>({variableId:v.id,obligatoria:v.obligatoria,valorPredeterminado:v.valorPredeterminado})),notasCambio:'Cambio QA v'+n},201);
    }
    if(!entry.restored){const v1=await version(entry.id,1),hashes=await Promise.all([2,3].map(async n=>sha(JSON.stringify(await design(entry.id,n)))));
        const body={ultimaVersionEsperada:3,disenoRecursoEsperadoId:v1.disenoRecursoId,motivo:'QA restaura snapshot de v1 conservando v2 y v3'};
        const started=Date.now(),responses=await Promise.all([c.post(base+`/api/plantillas/${entry.id}/versiones/1/restaurar`,{headers,data:body}),roles.Disenador.post(base+`/api/plantillas/${entry.id}/versiones/1/restaurar`,{headers,data:body})]);
        ok(responses.map(r=>r.status()).sort().join(',')==='201,409','Restauración concurrente 201/409');timings['restore'+entry.id]=Date.now()-started;
        entry.restored=4;persist();ok(JSON.stringify(await design(entry.id,4))===JSON.stringify(await design(entry.id,1)),'v4 idéntica a v1');
        ok(!(await version(entry.id,4)).publicada,'Restauración no publica');ok(JSON.stringify(await Promise.all([2,3].map(async n=>sha(JSON.stringify(await design(entry.id,n))))))===JSON.stringify(hashes),'v2/v3 intactas');
    }
 }
 if(!m.beforeA){const publication=await publish(m.clones[0].id,4);m.beforeA=await emit(publication,'Beneficiario A QA Clonado','Curso A QA');m.beforeAHash=sha(await(await c.get(base+m.beforeA.urlPdf)).body());persist();}
 // Impact preview, 10 versions changed, concurrency and deterministic replay.
 if(!m.bulk){const impact=await call('/api/firmantes/cambio-masivo/preview',{firmanteAnteriorId:previous.signer,firmaNuevaId:m.signatureB,nombre:'QA Clonado '});
    const targets=impact.elementos.filter(r=>m.clones.some(x=>x.id===r.objetivo.plantillaId)).map(r=>r.objetivo);ok(targets.length===10,'Impacto 10 visual/oficio');
    const body={operacionId:crypto.randomUUID(),firmanteAnteriorId:previous.signer,firmaNuevaId:m.signatureB,motivo:'QA cambio canónico A a B, futuras emisiones',confirmado:true,cantidadConfirmada:10,objetivos:targets};m.bulk={body};persist();
    const other={...body,operacionId:crypto.randomUUID()};const started=Date.now();
    const [r1,r2]=await Promise.all([call('/api/firmantes/cambio-masivo',body),call('/api/firmantes/cambio-masivo',other)]);
    const wins=[...r1,...r2].filter(r=>r.estado==='Actualizada'),conflicts=[...r1,...r2].filter(r=>r.httpEstado===409);
    ok(wins.length===10&&conflicts.length===10,'Cambio masivo concurrente: 10 ganadoras, 10 conflictos');timings.bulk10Ms=Date.now()-started;
    m.bulk.results=wins;persist();const count=h.sql('SELECT COUNT(*) FROM PlantillaVersion',db);await call('/api/firmantes/cambio-masivo',body);ok(h.sql('SELECT COUNT(*) FROM PlantillaVersion',db)===count,'Reintento no duplica versiones');
    await call('/api/firmantes/cambio-masivo',{...body,motivo:'Otra petición no puede reutilizar el ID'},200);
    ok(h.sql('SELECT COUNT(*) FROM PlantillaVersion',db)===count,'ID reutilizado con cambio rechazado por elemento');
 }
 if(!m.afterB)for(const result of m.bulk.results){ok(!(await version(result.plantillaId,result.nuevaVersion)).publicada,'Cambio masivo borrador antes de publicar explícitamente');}
 if(!m.afterB){const item=m.bulk.results.find(x=>x.plantillaId===m.clones[0].id),pub=await publish(item.plantillaId,item.nuevaVersion);m.afterB=await emit(pub,'Beneficiario B QA Clonado','Curso B QA');persist();}
 const oldSignatures=await call(`/api/documentos/${m.beforeA.id}/firmas`),newSignatures=await call(`/api/documentos/${m.afterB.id}/firmas`);
 ok(!oldSignatures[0].nombre.includes('Titular B')&&newSignatures[0].nombre.includes('Titular B'),'Históricos A, nuevas emisiones B');
 ok(sha(await(await c.get(base+m.beforeA.urlPdf)).body())===m.beforeAHash,'PDF A byte por byte intacto');
 // Document clone, canceled/revoked bases, no formal lifecycle linkage.
 if(!m.documentClones)m.documentClones=[];
 for(let index=m.documentClones.length;index<2;index++){
    const original=index===0?m.afterB:await call(`/api/documentos/${previous.lotDocuments[1].id}`);
    const source=await call(`/api/documentos/${original.id}/usar-como-base`,{},200,roles.Emisor);
    ok(!Object.keys(source.valores).some(k=>['FOLIO','QR','NUMERO_DOCUMENTO','FECHA'].includes(k)),'Identidad/fecha no precargada');
    const generated=await emit(source.publicacionPlantillaId,'Persona clonada QA '+index,'Curso clon diferente '+index);
    ok(generated.id!==original.id&&generated.folio!==original.folio&&generated.codigoValidacion!==original.codigoValidacion&&generated.estado==='Vigente','Nueva identidad/folio/código/estado');
    ok(Number(h.sql(`SELECT COUNT(*) FROM DocumentoRelacion WHERE DocumentoDestinoId=${generated.id}`,db))===0,'Clon no es reemisión');m.documentClones.push(generated);persist();
 }
 // Five-row batch after B using existing QA workbook; no new spreadsheet artifact authored here.
 if(!m.lot){const item=m.bulk.results.find(x=>x.plantillaId===m.clones[1].id),publication=await publish(item.plantillaId,item.nuevaVersion);
    const upload=await c.post(base+'/api/documentos/lotes/importaciones',{headers,multipart:{archivo:{name:'qa-clonado-5.xlsx',mimeType:'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',buffer:h.fs.readFileSync(h.path.join(old,'oficios-5.xlsx'))}}});ok(upload.status()===200,'Excel pequeño QA');const imp=await upload.json();
    const config={importacionId:imp.id,hoja:imp.hojas[0].nombre,publicacionPlantillaId:publication,mapeo:{NOMBRE:0,CURSO:1,FECHA:2}};ok((await call('/api/documentos/lotes/preview',config)).validas===5,'Preview 5 filas');
    m.lot=(await call('/api/documentos/lotes',{idempotencia:crypto.randomUUID(),configuracion:config,soloValidas:false})).id;persist();}
 const lot=await require('../LotesBackground/client.cjs').completeLot(c,base,m.lot,headers);ok(lot.exitosas===5&&!lot.fallidas,'Lote 5 server-side');m.lotDocuments=lot.filas.map(x=>({id:x.documentoId,folio:x.folio}));persist();
 for(const d of m.lotDocuments)ok((await call(`/api/documentos/${d.id}/firmas`))[0].nombre.includes('Titular B'),'Firma B en lote');
 for(const[kind,suffix]of [['pdfs.zip','zip'],['pdf-combinado','pdf'],['reporte-excel','xlsx'],['folios','csv']]){const r=await c.get(base+`/api/documentos/lotes/${m.lot}/${kind}`,{timeout:180000});ok(r.status()===200,'Exportación '+kind);h.fs.writeFileSync(h.path.join(h.out,'clonado-lote-'+kind.replace('.zip','')+'.'+suffix),await r.body());}
 for(const kind of ['png','jpg']){const r=await c.get(base+`/api/documentos/${m.documentClones[0].id}/${kind}`,{timeout:180000});ok(r.status()===200,'Clon exportable '+kind);h.fs.writeFileSync(h.path.join(h.out,'clonado.'+kind),await r.body());}
 const docs=[m.beforeA,m.afterB,...m.documentClones,...m.lotDocuments];m.qr=[];
 for(const d of docs){const[id,token,code,hash]=h.sql(`SELECT e.DocumentoId,e.TokenQr,e.CodigoValidacion,r.Sha256 FROM EmisionDocumento e JOIN Recurso r ON r.Id=e.PdfRecursoId WHERE e.DocumentoId=${d.id}`,db).split('\t');
    const bytes=await(await c.get(base+`/api/documentos/${id}/pdf`)).body();ok(sha(bytes)===hash.toLowerCase(),'PDF/hash canónico');h.fs.writeFileSync(h.path.join(h.out,'clonado-document-'+id+'.pdf'),bytes);
    const state=(await call('/api/documentos/'+id)).estado,expected=state==='Vigente';
    ok((await call('/api/validacion/documentos/'+token,undefined,200,anon)).esValido===expected,'QR público con estado histórico');ok((await call('/api/validacion/codigos/'+code,undefined,200,anon)).esValido===expected,'Validación manual con estado histórico');m.qr.push({id:Number(id),url:webBase+'/Validacion/Documento/'+token});}
 persist();ok(new Set(m.qr.map(x=>x.url)).size===docs.length,'QR diferentes');
 ok((await call('/api/documentos/buscar?nombre=Persona%20clonada%20QA')).total===2,'Buscador clones');ok((await call('/api/estadisticas/dashboard')).generados===Number(h.sql('SELECT COUNT(*) FROM Documento',db)),'Dashboard real');
 const diagnostic=await call('/api/configuracion/diagnostico');ok(diagnostic.databaseAvailable&&diagnostic.rendering.available&&!diagnostic.pendingMigrations,'Readiness/migraciones');
 b=await chromium.launch({channel:'chrome',headless:true});const ctx=await b.newContext({viewport:{width:1440,height:1000}}),page=await ctx.newPage(),errors=[];page.on('pageerror',e=>errors.push(e.message));
 await page.goto(webBase+'/Cuenta/Login');await page.locator('#Email').fill(h.credentials('Admin').email);await page.locator('#Password').fill(h.credentials('Admin').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL(webBase+'/');
 for(const entry of m.clones.slice(0,2)){
    await page.goto(webBase+`/Plantillas${entry.oficio?'/Oficios':''}?plantilla=${entry.id}&version=1`);await page.waitForFunction(()=>SistemaDocumentosPlantillasApi.isReady&&document.querySelector('#templatePersistenceBadge').textContent.includes('v1'));
    await page.locator('#templateHistory').click();await page.locator('#templateHistoryRows tr').first().waitFor();await page.waitForFunction(()=>getComputedStyle(document.querySelector('#templateHistoryModal')).opacity==='1');ok(await page.locator('#templateHistoryRows tr').count()>=5,'UI historial completo');
    await page.locator('#templateHistoryModal').screenshot({path:h.path.join(h.out,'clonado-history-'+(entry.oficio?'oficio':'visual')+'.png')});await page.locator('#templateHistoryModal [data-bs-dismiss="modal"]').click();await page.locator('#templateHistoryModal').waitFor({state:'hidden'});
    await page.locator('#previewTemplate').click();await page.locator('#templatePreviewModal').waitFor({state:'visible'});await page.waitForTimeout(900);await page.locator('#templatePreviewModal').screenshot({path:h.path.join(h.out,'clonado-preview-'+(entry.oficio?'oficio':'visual')+'.png')});
 }
 await page.goto(webBase+'/Firmantes/CambioMasivo');await page.locator('#bulkNewSignature option[value="'+m.signatureB+'"]').waitFor({state:'attached'});await page.locator('#bulkOldSigner').selectOption(String(previous.signer));await page.locator('#bulkNewSignature').selectOption(String(m.signatureB));await page.locator('#bulkName').fill('QA Clonado ');await page.locator('#bulkPreview').click();await page.waitForTimeout(700);
 await page.screenshot({path:h.path.join(h.out,'clonado-bulk-desktop.png'),fullPage:true});await page.setViewportSize({width:390,height:844});await page.waitForTimeout(300);ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),'Responsive bulk');await page.screenshot({path:h.path.join(h.out,'clonado-bulk-mobile.png'),fullPage:true});
 await page.goto(webBase+'/Documentos?documento='+m.documentClones[0].id);await page.getByRole('button',{name:'Duplicar / Usar como base',exact:true}).waitFor();await page.getByRole('button',{name:'Duplicar / Usar como base',exact:true}).click();await page.locator('#newDocumentForm').waitFor({state:'visible'});ok(await page.locator('[data-variable-key="NOMBRE"]').inputValue()==='Persona clonada QA 0','Web precarga datos editables');
 await page.screenshot({path:h.path.join(h.out,'clonado-documento-base.png'),fullPage:true});ok(errors.length===0,'Consola JS sin errores');
 // Restart official services then read every emitted clone/batch again.
 await b.close();b=null;await web.stop();await api.stop();api=await h.start('api',5158,env,'clonado-restart-api');web=await h.start('web',5188,{Api__BaseUrl:base,DataProtection__KeysPath:env.DataProtection__KeysPath,DataProtection__ProtectionMode:'Dpapi'},'clonado-restart-web');await api.ready();await web.ready();
 for(const d of docs){ok((await call('/api/documentos/'+d.id)).id===d.id,'Persistencia reinicio');}
 ok(sha(await(await c.get(base+m.beforeA.urlPdf)).body())===m.beforeAHash,'A después de reinicio intacto');
 ok(Number(h.sql("SELECT COUNT(*) FROM Bitacora WHERE Accion IN ('PlantillaClonada','PlantillaVersionRestaurada','DocumentoUsadoComoBase','CambioMasivoFirmante','CambioMasivoFirmanteResultados')",db))>=25,'Auditoría nuevas operaciones');
 h.save('clonado-result.json',{checks,database:db,isolatedStorage:env.Storage__RootPath,templates:10,newDocuments:docs.length,bulk10:10,concurrentRestoration:true,concurrentBulk:true,idempotency:true,historyIntact:true,publicValidation:true,afterRestart:true,timings,sqlReadRetries:h.transientSqlReadRetries});console.log(JSON.stringify({checks,templates:10,documents:docs.length,bulk10:true,concurrency:true,afterRestart:true}));
}finally{await b?.close();for(const c of clients)await c.dispose();await web?.stop();await api?.stop();}})().catch(e=>{h.save('clonado-error-private.json',{name:e.name,message:e.message,stack:String(e.stack).split('\n').slice(0,5)});h.reportFailure(e);});
