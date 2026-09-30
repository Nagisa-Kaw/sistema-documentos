// QA persistida: reanudar este mismo manifiesto nunca crea de nuevo lotes completados.
const {fs,path,assert,repo,out,connection,config,sql,credentials,save,start,pause,secrets}=require('../Produccion/helpers.cjs');
const {chromium,request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const crypto=require('node:crypto'),{execFileSync}=require('node:child_process'),database='sistema_documentos_lotes_qa_20260929',apiUrl='http://localhost:5145',webUrl='http://localhost:5175',headers={'X-SistemaDocs-Request':'1'};
const mfile=path.join(out,'background-manifest.json'),m=fs.existsSync(mfile)?JSON.parse(fs.readFileSync(mfile)):{};
const persist=()=>save('background-manifest.json',m),qaSql=q=>sql(q,database);
const env={ConnectionStrings__DefaultConnection:connection.replace(/database=[^;]+/i,'database='+database),Storage__RootPath:path.join(out,'storage'),
 DataProtection__KeysPath:path.join(out,'keys'),DataProtection__ProtectionMode:'Dpapi',Documentos__PublicBaseUrl:webUrl,Cors__AllowedOrigins__0:webUrl,
 Lotes__MaxRows:'2000',Lotes__MaxConcurrentRows:'2',Lotes__MaxConcurrentLots:'2',Logging__LogLevel__Microsoft:'Warning'};
for(const key of Object.keys(secrets).filter(k=>/^DevelopmentUsers:[^:]+:Password$/.test(k)))if(!['Admin','Emisor','Disenador','Consulta'].includes(key.split(':')[1]))env[key.replaceAll(':','__')]='';
fs.mkdirSync(env.DataProtection__KeysPath,{recursive:true});
(async()=>{
 let api=await start('api',5145,env,'background-api'),web=await start('web',5175,{Api__BaseUrl:apiUrl,DataProtection__KeysPath:env.DataProtection__KeysPath,DataProtection__ProtectionMode:'Dpapi'},'background-web'),browser;
 const emitter=await request.newContext(),admin=await request.newContext();
 let checks=0;function ok(v,label){assert(v,label);checks++;}
 async function call(route,data,expected=200,client=emitter){const r=await client.fetch(apiUrl+route,{method:data===undefined?'GET':'POST',data,headers});if(r.status()!==expected){save('last-http-error.json',{route:route.split('/').slice(0,5).join('/'),status:r.status(),problem:await r.json().catch(()=>({}))});}assert.equal(r.status(),expected);checks++;return expected===204?null:r.json();}
 async function login(client,role){return call('/api/auth/login',credentials(role),200,client);}
 async function progressed(id,before){for(let i=0;i<30;i++){if((await call('/api/documentos/lotes/'+id)).exitosas>before)return;await pause(1000);}throw Error('No avanzó el worker durante la prueba independiente del navegador');}
 async function upload(file,name=path.basename(file),expected=200){const r=await emitter.post(apiUrl+'/api/documentos/lotes/importaciones',{headers,multipart:{archivo:{name,mimeType:'application/octet-stream',buffer:fs.readFileSync(file)}}});assert.equal(r.status(),expected);checks++;return r.json();}
 async function create(key,file,count){if(m[key])return m[key];const imp=await upload(file),body={idempotencia:crypto.randomUUID(),configuracion:{importacionId:imp.id,hoja:imp.hojas[0].nombre,publicacionPlantillaId:1,mapeo:{NOMBRE:0,CURSO:1,FECHA:2,HORAS:3,APROBADO:4}},soloValidas:false};
   ok(imp.hojas[0].filas.length<=25&&imp.totalesHojas[imp.hojas[0].nombre]===count,'bounded import');const preview=await call('/api/documentos/lotes/preview',body.configuracion);ok(preview.validas===count&&preview.filas.length<=25,'all rows validated / paginated');
   const results=await Promise.all([call('/api/documentos/lotes',body),call('/api/documentos/lotes',body)]);ok(results[0].id===results[1].id,'create replay');m[key]={id:results[0].id,count,created:new Date().toISOString()};persist();return m[key];}
 async function waitLot(lot){const begin=Date.now();while(Date.now()-begin<3600000){const state=await call('/api/documentos/lotes/'+lot.id);if(['Completado','CompletadoConErrores','Fallido','Cancelado'].includes(state.estado)){ok(state.estado==='Completado'&&state.exitosas===lot.count&&state.fallidas===0,'completed volume');lot.result=state;lot.seconds=(new Date(state.finalizadoEn+'Z')-new Date(state.iniciadoEn+'Z'))/1000;persist();return state;}if(Date.now()-(lot.lastProgress||0)>30000){console.log(JSON.stringify({batch:lot.count,generated:state.exitosas,pending:state.pendientes,inFlight:state.procesando,errors:state.fallidas}));lot.lastProgress=Date.now();try{m.memorySamples??=[];m.memorySamples.push(JSON.parse(execFileSync('powershell.exe',['-NoProfile','-Command',`Get-Process -Id ${api.proc.pid} | Select-Object WorkingSet64,PeakWorkingSet64,CPU | ConvertTo-Json -Compress`],{encoding:'utf8',windowsHide:true})));persist();}catch{}}await pause(3000);}throw Error('Timeout QA lote');}
 try{
  await api.ready();await web.ready();await login(emitter,'Emisor');await login(admin,'Admin');
  if(m.lot10&&!m.lot10.result&&(await call('/api/documentos/lotes/'+m.lot10.id)).estado==='Fallido'){
    m.failedSetupLots??=[];m.failedSetupLots.push(m.lot10.id);delete m.lot10;persist();
  }
  browser=await chromium.launch({channel:'chrome',headless:true});const context=await browser.newContext(),page=await context.newPage();
  await page.goto(webUrl+'/Cuenta/Login');await page.locator('#Email').fill(credentials('Emisor').email);await page.locator('#Password').fill(credentials('Emisor').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL(webUrl+'/');
  const javascriptErrors=[];page.on('pageerror',e=>javascriptErrors.push(e.message));
  for(const count of [10,50,100,1000]){
   const lot=await create('lot'+count,path.join(out,'outputs/qa',`lote-${count}.xlsx`),count);
   if(lot.result){console.log('Lote '+count+' existente conservado.');continue;}
   await Promise.all([call(`/api/documentos/lotes/${lot.id}/iniciar`,{}),call(`/api/documentos/lotes/${lot.id}/iniciar`,{})]);
   if(count===10){
    await page.goto(webUrl+'/Documentos/Masiva?lote='+lot.id);await page.locator('#batchProgressText').filter({hasText:'proces'}).waitFor({timeout:15000});
    await page.close();const before=(await call('/api/documentos/lotes/'+lot.id)).exitosas;await progressed(lot.id,before);
    ok(true,'continues after closing tab');m.tabClosed=true;persist();
   }
   if(count===50&&!m.webStopped){await web.stop();const before=(await call('/api/documentos/lotes/'+lot.id)).exitosas;await progressed(lot.id,before);ok(true,'Web stopped but API continues');m.webStopped=true;persist();}
   if(count===100&&!m.pauseResume){await pause(5000);await call(`/api/documentos/lotes/${lot.id}/pausar`,{});await pause(5000);const a=await call('/api/documentos/lotes/'+lot.id);await pause(4000);const b=await call('/api/documentos/lotes/'+lot.id);ok(a.exitosas===b.exitosas&&b.estado==='Pausado','pause persisted');await call(`/api/documentos/lotes/${lot.id}/reanudar`,{});m.pauseResume=true;persist();}
   if(count===1000&&!m.restart){await pause(7000);const before=Number(qaSql('SELECT COUNT(*) FROM Documento'));await api.stop();api=await start('api',5145,env,'background-api-restarted');await api.ready();await login(emitter,'Emisor');await login(admin,'Admin');m.restart={confirmedBefore:before,utc:new Date().toISOString()};persist();}
   await waitLot(lot);console.log(JSON.stringify({batch:count,seconds:lot.seconds,generated:lot.result.exitosas}));
  }
  const xls=await create('xls',path.join(out,'lote-real.xls'),5);if(!xls.result){await call(`/api/documentos/lotes/${xls.id}/iniciar`,{});await waitLot(xls);}m.xls=true;persist();
  const id=m.lot1000.id,ids=qaSql(`SELECT DocumentoId FROM LoteDetalle WHERE LoteId='${id}' ORDER BY Fila`).split(/\r?\n/).map(Number);ok(ids.length===1000&&new Set(ids).size===1000,'1000 distinct document links');
  const unique=qaSql(`SELECT COUNT(*),COUNT(DISTINCT e.Folio),COUNT(DISTINCT e.TokenQr),COUNT(DISTINCT e.PdfRecursoId) FROM LoteDetalle l JOIN EmisionDocumento e ON e.DocumentoId=l.DocumentoId WHERE l.LoteId='${id}'`).split('\t').map(Number);ok(unique.every(x=>x===1000),'1000 unique folios / QR / PDF resources');
  const resources=qaSql(`SELECT d.DocumentoId,r.Uri,r.Sha256,r.Bytes FROM LoteDetalle d JOIN EmisionDocumento e ON e.DocumentoId=d.DocumentoId JOIN Recurso r ON r.Id=e.PdfRecursoId WHERE d.LoteId='${id}' ORDER BY d.Fila`).split(/\r?\n/).map(row=>{const [documentId,uri,sha,bytes]=row.split('\t');const file=path.join(out,'storage',uri),buffer=fs.readFileSync(file);ok(buffer.subarray(0,5).toString()==='%PDF-'&&buffer.length>1000&&buffer.length===Number(bytes),'PDF envelope');ok(crypto.createHash('sha256').update(buffer).digest('hex')===sha,'PDF SHA');return{id:Number(documentId),path:file,sha};});save('volume-pdfs.json',resources);
  const zip=await emitter.get(apiUrl+`/api/documentos/lotes/${id}/pdfs.zip`,{timeout:180000});ok(zip.status()===200,'ZIP1000');fs.writeFileSync(path.join(out,'lote-1000.zip'),await zip.body());
  const samples=Array.from({length:20},(_,i)=>resources[Math.round(i*999/19)]);save('qr-samples.json',samples.map(x=>({...x,historical:false})));
  for(const role of ['Anonimo','Disenador','Consulta','Admin','Emisor']){
   const client=await request.newContext();if(role!=='Anonimo')await login(client,role);
   const expected=role==='Anonimo'?401:['Disenador','Consulta'].includes(role)?403:role==='Admin'?404:200;
   await call('/api/documentos/lotes/'+id,undefined,expected,client);if(expected!==200)await call(`/api/documentos/lotes/${id}/pausar`,{},expected,client);await client.dispose();
  }
  await upload(path.join(out,'outputs/qa/lote-10.xlsx'),'falsa.xls',400);await upload(path.join(out,'outputs/qa/lote-2001.xlsx'),undefined,400);
  m.checks=checks;m.metrics=await call('/api/configuracion/diagnostico',undefined,200,admin);m.javascriptErrors=javascriptErrors;m.unique=unique;persist();
  save('background-result.json',{database,storageIsolated:true,checks,volumes:[10,50,100,1000].map(n=>({count:n,seconds:m['lot'+n].seconds})),tabClosed:m.tabClosed,webStopped:m.webStopped,restart:m.restart,pauseResume:m.pauseResume,xls:m.xls,pdfCount:1000,unique,docsPerMinute:60000/m.lot1000.seconds,javascriptErrors});
  console.log(JSON.stringify({checks,volumes:'10/50/100/1000 OK',xls:true}));
 }finally{await emitter.dispose();await admin.dispose();if(browser)await browser.close();await api.stop();await web.stop();}
})().catch(require('../Produccion/helpers.cjs').reportFailure);
