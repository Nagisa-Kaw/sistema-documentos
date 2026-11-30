// Inyección local y reversible de renderer no disponible. Solo BD/Storage QA.
const {fs,path,out,assert,connection,secrets,sql,start,pause,save,credentials}=require('../Produccion/helpers.cjs');
const {request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright'),crypto=require('node:crypto');
const database='sistema_documentos_lotes_qa_20260929',base='http://localhost:5145',headers={'X-SistemaDocs-Request':'1'};
const env={ConnectionStrings__DefaultConnection:connection.replace(/database=[^;]+/i,'database='+database),Storage__RootPath:path.join(out,'storage'),
 DataProtection__KeysPath:path.join(out,'keys'),DataProtection__ProtectionMode:'Dpapi',Documentos__PublicBaseUrl:'http://localhost:5175',
 Lotes__MaxAttempts:'1',Lotes__MaxConcurrentRows:'1',Logging__LogLevel__Microsoft:'Warning'};
for(const key of Object.keys(secrets).filter(k=>/^DevelopmentUsers:[^:]+:Password$/.test(k)))if(!['Admin','Emisor','Disenador','Consulta'].includes(key.split(':')[1]))env[key.replaceAll(':','__')]='';
(async()=>{let api;const client=await request.newContext();let checks=0;
 const call=async(route,data,status=200)=>{const r=await client.fetch(base+route,{headers,method:data===undefined?'GET':'POST',data});assert.equal(r.status(),status);checks++;return r.json();};
 const counts=()=>sql('SELECT (SELECT COUNT(*) FROM Documento),(SELECT COUNT(*) FROM Recurso),(SELECT COUNT(*) FROM DocumentoFirma)',database);
 async function terminal(id){for(let i=0;i<200;i++){const state=await call('/api/documentos/lotes/'+id);if(['Fallido','Completado'].includes(state.estado))return state;await pause(1000);}throw Error('Retry QA timeout');}
 try{
  api=await start('api',5145,{...env,Rendering__ExecutablePath:path.join(out,'renderer-no-disponible.exe')},'retry-renderer-unavailable');await api.ready();await call('/api/auth/login',credentials('Emisor'));
  const manifest=path.join(out,'retry-manifest.json');let lot=fs.existsSync(manifest)?JSON.parse(fs.readFileSync(manifest)):null;
  if(!lot){const r=await client.post(base+'/api/documentos/lotes/importaciones',{headers,multipart:{archivo:{name:'retry.xls',mimeType:'application/octet-stream',buffer:fs.readFileSync(path.join(out,'lote-real.xls'))}}});assert.equal(r.status(),200);const imp=await r.json();
   lot=await call('/api/documentos/lotes',{idempotencia:crypto.randomUUID(),configuracion:{importacionId:imp.id,hoja:imp.hojas[0].nombre,publicacionPlantillaId:1,mapeo:{NOMBRE:0,CURSO:1,FECHA:2,HORAS:3,APROBADO:4}},soloValidas:false});save('retry-manifest.json',lot);}
  const before=counts();let failed=await call('/api/documentos/lotes/'+lot.id);
  if(failed.estado==='Preparado'){await call(`/api/documentos/lotes/${lot.id}/iniciar`,{});failed=await terminal(lot.id);}
  if(failed.estado!=='Completado'){
   assert.equal(failed.estado,'Fallido');assert.equal(failed.reintentables,5);assert.equal(failed.exitosas,0);assert.equal(counts(),before);checks+=4;
   assert.equal(sql(`SELECT COUNT(*) FROM LoteDetalle WHERE LoteId='${lot.id}' AND Intentos=1 AND DocumentoId IS NULL`,database),'5');checks++;
   await api.stop();api=await start('api',5145,{...env,Lotes__MaxAttempts:'3'},'retry-renderer-restored');await api.ready();await call('/api/auth/login',credentials('Emisor'));
   await call(`/api/documentos/lotes/${lot.id}/reintentar`,{});const success=await terminal(lot.id);assert.equal(success.estado,'Completado');assert.equal(success.exitosas,5);checks+=2;
  }
  assert.equal(sql(`SELECT COUNT(*),COUNT(DISTINCT DocumentoId) FROM LoteDetalle WHERE LoteId='${lot.id}'`,database),'5\t5');checks++;
  assert(Number(sql(`SELECT COUNT(*) FROM Bitacora WHERE EntidadId='${lot.id}' AND Accion='LoteReintentado'`,database))>0);checks++;
  save('retry-result.json',{checks,rendererFailureNoPartial:true,allFiveRetryable:true,manualRetryAfterRestoring:true,uniqueDocuments:5});console.log('Renderer caído: sin Documento/Recurso/Firma parcial; 5 filas recuperadas mediante reintento, sin duplicados.');
 }finally{if(api)await api.stop();await client.dispose();}
})().catch(require('../Produccion/helpers.cjs').reportFailure);
