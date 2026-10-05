// Reads an advanced main snapshot, then clones ONLY in isolated QA. No historical/main writes.
const h=require('../Oficios/helpers.cjs'),{request,chromium}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const db='sistema_documentos_lotes_qa_20260929',base='http://localhost:5158',webBase='http://localhost:5188',headers={'X-SistemaDocs-Request':'1'};
const qa=h.path.resolve(h.out,'../2026-09-29-lotes-background'),old=JSON.parse(h.fs.readFileSync(h.path.join(h.out,'../2026-10-02-oficios/oficio-manifest.json')));
const file=h.path.join(h.out,'clonado-manifest.json'),m=JSON.parse(h.fs.readFileSync(file)),save=()=>h.save('clonado-manifest.json',m);
const env={ConnectionStrings__DefaultConnection:h.connection.replace(/database=[^;]+/i,'database='+db),Storage__RootPath:h.path.join(qa,'storage'),DataProtection__KeysPath:h.path.join(qa,'keys'),DataProtection__ProtectionMode:'Dpapi',Documentos__PublicBaseUrl:webBase,Cors__AllowedOrigins__0:webBase};
(async()=>{let api,web,b,c;let checks=0;try{
 const row=h.sql("SELECT v.Id,r.Uri FROM Plantilla p JOIN PlantillaVersion v ON v.PlantillaId=p.Id JOIN Recurso r ON r.Id=v.DisenoRecursoId WHERE p.Nombre='Plantilla avanzada' ORDER BY v.Numero DESC LIMIT 1",'sistema_documentos');h.assert(row,'Advanced historical source exists');
 const [sourceId,uri]=row.split('\t'),sourceRoot=h.path.join(h.repo,'backend/SistemaDocumentos.Api/App_Data/recursos'),sourcePath=h.path.resolve(sourceRoot,uri);h.assert(sourcePath.startsWith(sourceRoot+h.path.sep));
 const snapshot=JSON.parse(h.fs.readFileSync(sourcePath));
 // Only institutional fixture identities change when crossing databases. No layout/element whitelist/filtering.
 const walk=items=>{for(const o of items||[]){if(o.data?.kind==='firmante')o.data.firmaId=old.signature;else walk(o.objects);}};walk(snapshot.canvas.objects);
 const variables=h.sql(`SELECT v.Clave,pv.Obligatoria,pv.ValorPredeterminado FROM PlantillaVariable pv JOIN Variable v ON v.Id=pv.VariableId WHERE pv.PlantillaVersionId=${Number(sourceId)} ORDER BY v.Clave`,'sistema_documentos').split(/\r?\n/).filter(Boolean).map(r=>r.split('\t'));
 const qaVars=Object.fromEntries(h.sql('SELECT Clave,Id FROM Variable',db).split(/\r?\n/).filter(Boolean).map(r=>r.split('\t')));
 const bindings=variables.map(([key,required,value])=>{h.assert(qaVars[key],'QA catalog has historical key');return{variableId:Number(qaVars[key]),obligatoria:required==='1',valorPredeterminado:value==='NULL'?null:value};});
 api=await h.start('api',5158,env,'clonado-advanced-api');web=await h.start('web',5188,{Api__BaseUrl:base,DataProtection__KeysPath:env.DataProtection__KeysPath,DataProtection__ProtectionMode:'Dpapi'},'clonado-advanced-web');await api.ready();await web.ready();
 c=await request.newContext();const call=async(route,data,expected=200)=>{const r=await c.fetch(base+route,{method:data===undefined?'GET':'POST',headers,data});h.assert.equal(r.status(),expected);checks++;return r.json();};await call('/api/auth/login',h.credentials('Admin'));
 if(!m.advanced){const t=await call('/api/plantillas',{nombre:'QA Snapshot avanzado completo',descripcion:'Adaptación únicamente de referencias institucionales a QA'},201);
    const v=await call(`/api/plantillas/${t.id}/versiones`,{numero:1,tipoDocumentoId:old.type,institucionVersionId:old.institutionVersion,anchoPt:snapshot.pageWidth,altoPt:snapshot.pageHeight,diseno:snapshot,variables:bindings,notasCambio:'Fuente avanzada histórica, solo QA'},201);
    const clone=await call(`/api/plantillas/${t.id}/versiones/1/clonar`,{nombre:'QA Copia snapshot avanzado completo',disenoRecursoEsperadoId:v.disenoRecursoId},201);m.advanced={source:t.id,clone:clone.plantillaId};save();}
 const loaded=await call(`/api/plantillas/${m.advanced.clone}/versiones/1/diseno`);h.assert.deepEqual(loaded,snapshot);checks++;
 b=await chromium.launch({channel:'chrome',headless:true});const ctx=await b.newContext({viewport:{width:1440,height:1000}}),page=await ctx.newPage();const errors=[];page.on('pageerror',e=>errors.push(e.message));
 await page.goto(webBase+'/Cuenta/Login');await page.locator('#Email').fill(h.credentials('Admin').email);await page.locator('#Password').fill(h.credentials('Admin').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL(webBase+'/');
 await page.goto(webBase+`/Plantillas?plantilla=${m.advanced.clone}&version=1`);await page.waitForFunction(()=>SistemaDocumentosPlantillasApi.isReady&&document.querySelector('#templatePersistenceBadge').textContent.includes('v1'));
 await page.locator('#previewTemplate').click();await page.locator('#templatePreviewModal').waitFor({state:'visible'});await page.waitForFunction(()=>getComputedStyle(document.querySelector('#templatePreviewModal')).opacity==='1');await page.waitForTimeout(500);
 await page.locator('#templatePreviewModal').screenshot({path:h.path.join(h.out,'clonado-advanced-preview.png')});h.assert.equal(errors.length,0);checks++;
 h.save('clonado-advanced-result.json',{checks,completeJsonIdentical:true,historicalSourceReadOnly:true,fixtureAdaptation:'institution/type/signature identity only to match isolated QA database',topLevelElements:snapshot.canvas.objects.length,mode:snapshot.editorMode||'visual',pageWidth:snapshot.pageWidth,pageHeight:snapshot.pageHeight});console.log(JSON.stringify({checks,advancedJsonIdentical:true,elements:snapshot.canvas.objects.length}));
}finally{await b?.close();await c?.dispose();await web?.stop();await api?.stop();}})().catch(h.reportFailure);
