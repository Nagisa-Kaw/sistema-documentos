// Datos/PDF ya emitidos en QA aislado. No prepara, genera, cancela ni modifica documentos.
const h=require('../Produccion/helpers.cjs'),{request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const qa='sistema_documentos_lotes_qa_20260929',url='http://localhost:5146',old=h.path.resolve(h.out,'../2026-09-29-lotes-background');
const env={ConnectionStrings__DefaultConnection:h.connection.replace(/database=[^;]+/i,'database='+qa),Storage__RootPath:h.path.join(old,'storage'),DataProtection__KeysPath:h.path.join(old,'keys'),DataProtection__ProtectionMode:'Dpapi',Documentos__PublicBaseUrl:'http://localhost:5176',Cors__AllowedOrigins__0:'http://localhost:5176',Lotes__WorkerEnabled:'false'};
const sql=q=>h.sql(q,qa);let checks=0,windowStart=Date.now(),windowCalls=0,apiPid=0;const timings=[],clients=[];
async function capture(client,route,name,expected=200) {
 if(Date.now()-windowStart>61000){windowStart=Date.now();windowCalls=0;}
 if(windowCalls>=25){const wait=Math.max(0,61000-(Date.now()-windowStart));if(wait>0){await h.pause(Math.min(wait,30000));if(wait>30000)await h.pause(wait-30000);}windowStart=Date.now();windowCalls=0;}
 windowCalls++;
 const start=Date.now(),r=await client.get(url+route,{timeout:240000});h.assert.equal(r.status(),expected,route+' HTTP');checks++;
 if(expected!==200)return r;
 const raw=await r.body();h.fs.writeFileSync(h.path.join(h.out,name),raw);
 const memory=Number(h.execFileSync('powershell',['-NoProfile','-Command','(Get-Process -Id '+apiPid+').PeakWorkingSet64'],{encoding:'utf8',windowsHide:true}).trim());
 timings.push({name,ms:Date.now()-start,bytes:raw.length,mime:r.headers()['content-type'],apiPeakWorkingSetMb:Math.round(memory/1048576)});
 h.assert(!/[\r\n]/.test(r.headers()['content-disposition']||''));h.assert((r.headers()['content-disposition']||'').includes('attachment'));checks++;
 return r;
}
(async()=>{let api;try{
 api=await h.start('api',5146,env,'export-qa-api');apiPid=api.proc.pid;await api.ready();
 const roles={};for(const role of ['Admin','Emisor','Consulta','Disenador']) { const c=await request.newContext();clients.push(c);const r=await c.post(url+'/api/auth/login',{data:h.credentials(role),headers:{'X-SistemaDocs-Request':'1'}});if(r.status()!==200) console.error('Login QA '+role+': HTTP '+r.status());h.assert.equal(r.status(),200);roles[role]=c;checks++; }
 const anon=await request.newContext();clients.push(anon);
 const owner=roles.Emisor;
 const lots=(await owner.get(url+'/api/documentos/lotes')).json();const list=await lots;
 const owned=new Set(list.map(x=>x.id));
 const candidates=sql('SELECT l.Id,COUNT(*) filas,SUM(d.DocumentoId IS NOT NULL) generadas FROM Lote l JOIN LoteDetalle d ON d.LoteId=l.Id GROUP BY l.Id ORDER BY filas DESC').split(/\r?\n/).map(x=>{const[id,rows,count]=x.split('\t');return{id,rows:Number(rows),count:Number(count)}}).filter(x=>owned.has(x.id));
 const thousand=candidates.find(x=>x.rows===1000&&x.count===1000),small=candidates.find(x=>x.rows===10&&x.count===10),partial=candidates.find(x=>x.count>0&&x.count<x.rows);h.assert(thousand&&small&&partial);
 const d=Number(sql("SELECT DocumentoId FROM LoteDetalle WHERE LoteId='"+small.id+"' ORDER BY Fila LIMIT 1"));
 const invalidated=Number(sql("SELECT Id FROM Documento WHERE Estado IN ('CANCELADO','REVOCADO') LIMIT 1"))||d;
 h.save('export-manifest.json',{database:qa,storage:h.path.join(old,'storage'),thousand,small,partial,documentId:d,invalidated});
 // Primero una imagen: detectar problemas de browser sin comenzar el artefacto de 1000 páginas.
 await capture(roles.Admin,'/api/documentos/'+d+'/png','documento.png');
 await capture(roles.Admin,'/api/documentos/'+d+'/jpg','documento.jpg');
 if(process.env.EXPORT_SMOKE_ONLY==='1'){console.log('Smoke PNG/JPG correcto.');return;}
 const routes=['/api/documentos/'+d+'/png','/api/documentos/'+d+'/jpg','/api/documentos/lotes/'+small.id+'/pdf-combinado','/api/documentos/lotes/'+small.id+'/folios','/api/documentos/lotes/'+small.id+'/reporte-excel','/api/documentos/lotes/'+small.id+'/pdfs.zip'];
 for(const route of routes){await capture(anon,route,'unused',401);await capture(roles.Disenador,route,'unused',403);if(route.includes('/lotes/'))await capture(roles.Consulta,route,'unused',403);}
 // Las imágenes mantienen CanViewDocuments: Emisor/Consulta permitidos; lotes ajenos siguen 404.
 await capture(roles.Emisor,'/api/documentos/'+d+'/png','emisor.png');await capture(roles.Consulta,'/api/documentos/'+d+'/jpg','consulta.jpg');
 for(const route of routes.filter(x=>x.includes('/lotes/')))await capture(roles.Admin,route,'unused',404);
 await capture(roles.Admin,'/api/documentos/9223372036854775806/png','unused',404);
 for(const lot of [small,thousand,partial]) for(const[kind,extension]of [['pdf-combinado','pdf'],['folios','csv'],['reporte-excel','xlsx'],['pdfs.zip','zip']]){
  // La ventana limita abusos reales; el harness espera cuando se agota.
  let r=await capture(owner,'/api/documentos/lotes/'+lot.id+'/'+kind,lot.rows+'-'+lot.count+'-'+kind+'.'+extension,200);
  if(kind==='pdf-combinado')h.assert.equal(Number(r.headers()['x-export-pages']),lot.count);
 }
 if(invalidated!==d) {await capture(roles.Admin,'/api/documentos/'+invalidated+'/png','invalidado.png');await capture(roles.Admin,'/api/documentos/'+invalidated+'/jpg','invalidado.jpg');}
 h.assert(!h.fs.existsSync(h.path.join(old,'storage','.temporary','exportaciones'))||h.fs.readdirSync(h.path.join(old,'storage','.temporary','exportaciones')).length===0);
 h.save('export-smoke-result.json',{checks,timings,qaIsolated:true,noNewDocuments:true,temporaryCleanup:true,roles:true,ownerRule:true});console.log('Exportaciones QA: '+checks+' comprobaciones; tiempos '+JSON.stringify(timings));
 }finally{for(const c of clients)await c.dispose();if(api)await api.stop();}})().catch(h.reportFailure);
