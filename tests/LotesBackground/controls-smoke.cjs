// Corre contra el QA aislado ya activo; evidencia separada, ninguna emisión en BD principal.
const {fs,path,assert,out,credentials,save,sql,pause}=require('../Produccion/helpers.cjs');
const {request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');const crypto=require('node:crypto');
const api='http://localhost:5145',headers={'X-SistemaDocs-Request':'1'},database='sistema_documentos_lotes_qa_20260929';
const mfile=path.join(out,'controls-manifest.json'),m=fs.existsSync(mfile)?JSON.parse(fs.readFileSync(mfile)):{};const persist=()=>save('controls-manifest.json',m);
(async()=>{const emitter=await request.newContext(),admin=await request.newContext(),anon=await request.newContext();let checks=0;
 async function call(route,data,expected=200,client=emitter){const r=await client.fetch(api+route,{method:data===undefined?'GET':'POST',data,headers});assert.equal(r.status(),expected);checks++;return expected===204?null:r.json();}
 const count=()=>Number(sql('SELECT COUNT(*) FROM Documento',database));
 async function create(key){if(m[key])return m[key];const upload=await emitter.post(api+'/api/documentos/lotes/importaciones',{headers,multipart:{archivo:{name:'controls.xlsx',mimeType:'application/octet-stream',buffer:fs.readFileSync(path.join(out,'outputs/qa/lote-10.xlsx'))}}});assert.equal(upload.status(),200);const imp=await upload.json();
  const body={idempotencia:crypto.randomUUID(),configuracion:{importacionId:imp.id,hoja:imp.hojas[0].nombre,publicacionPlantillaId:1,mapeo:{NOMBRE:0,CURSO:1,FECHA:2,HORAS:3,APROBADO:4}},soloValidas:false};
  m[key]=await call('/api/documentos/lotes',body);persist();return m[key];}
 async function until(id,test){for(let i=0;i<200;i++){const state=await call('/api/documentos/lotes/'+id);if(test(state))return state;await pause(1000);}throw Error('Control QA timeout');}
 try{
  await call('/api/auth/login',credentials('Emisor'));await call('/api/auth/login',credentials('Admin'),200,admin);
  for(const role of ['Anonimo','Disenador','Consulta','Admin','Emisor']){const client=await request.newContext();if(role!=='Anonimo')await call('/api/auth/login',credentials(role),200,client);
   const expected=role==='Anonimo'?401:['Disenador','Consulta'].includes(role)?403:200;
   await call('/api/documentos/lotes',undefined,expected,client);await client.dispose();}
  const cancelled=await create('cancelled');if(!m.cancelledResult){await call(`/api/documentos/lotes/${cancelled.id}/iniciar`,{});await until(cancelled.id,s=>s.exitosas>=1);await call(`/api/documentos/lotes/${cancelled.id}/cancelar`,{});m.cancelledResult=await until(cancelled.id,s=>s.procesando===0);persist();}
  assert.equal(m.cancelledResult.estado,'Cancelado');assert(m.cancelledResult.exitosas>0&&m.cancelledResult.canceladas>0);checks+=2;
  const docsBefore=count();await call(`/api/documentos/lotes/${cancelled.id}/reanudar`,{},409);await call(`/api/documentos/lotes/${cancelled.id}/reintentar`,{},409);await call(`/api/documentos/lotes/${cancelled.id}`,undefined,404,admin);
  for(const row of m.cancelledResult.filas.filter(x=>x.documentoId)){await call('/api/documentos/'+row.documentoId);const pdf=await emitter.get(api+`/api/documentos/${row.documentoId}/pdf`);assert.equal(pdf.status(),200);checks++;}
  const a=await create('simultaneousA'),b=await create('simultaneousB');if(!m.simultaneousResults){await Promise.all([call(`/api/documentos/lotes/${a.id}/iniciar`,{}),call(`/api/documentos/lotes/${b.id}/iniciar`,{})]);
   const [ra,rb]=await Promise.all([until(a.id,s=>s.estado==='Completado'),until(b.id,s=>s.estado==='Completado')]);m.simultaneousResults=[ra,rb];persist();}
  const links=m.simultaneousResults.flatMap(lot=>lot.filas.map(x=>x.documentoId));assert.equal(links.length,20);assert.equal(new Set(links).size,20);checks+=2;
  for(const lot of m.simultaneousResults)for(const row of lot.filas){assert.equal(sql(`SELECT LoteId FROM LoteDetalle WHERE DocumentoId=${Number(row.documentoId)}`,database),lot.id);checks++;}
  const first=m.simultaneousResults[0].filas[0];await call(`/api/documentos/lotes/${a.id}/filas/${first.fila}/preparar`,{},410);await call(`/api/documentos/lotes/${a.id}/filas/${first.fila}/confirmar`,{preparacionId:crypto.randomUUID()},410);
  await call(`/api/documentos/lotes/${a.id}/reintentar`,{},409);
  for(const [name,bytes] of [['corrupto.xlsx',Buffer.from('no es Excel')],['corrupto.xls',Buffer.from('no es BIFF')],['grande.xlsx',Buffer.alloc(5*1024*1024+1)]]){const r=await emitter.post(api+'/api/documentos/lotes/importaciones',{headers,multipart:{archivo:{name,mimeType:'application/octet-stream',buffer:bytes}}});assert.equal(r.status(),400);checks++;}
  await call('/api/documentos/lotes',undefined,401,anon);
  const audit=Number(sql("SELECT COUNT(*) FROM Bitacora WHERE Entidad='Lote' AND Accion IN ('LoteIniciado','LotePausado','LoteReanudado','LoteCancelado','LoteFinalizado')",database));assert(audit>0);
  save('controls-result.json',{checks,cancellationKeepsIssued:true,simultaneousLots:true,ownership:'Admin other lot 404',roles:'401/403/200',oldCoordinator:'410',invalidFiles:'400',audit,docsBefore});console.log(JSON.stringify({checks,cancellationKeepsIssued:true,simultaneousLots:true}));
 }finally{await emitter.dispose();await admin.dispose();await anon.dispose();}
})().catch(require('../Produccion/helpers.cjs').reportFailure);
