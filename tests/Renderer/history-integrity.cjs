const {fs,path,assert,execFileSync,repo,out,config,mysql,sql,credentials,save,start}=require('../Produccion/helpers.cjs');
const {request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const backup='C:/Users/Jorge/Documents/SistemaDocumentos/RespaldosBD/pre-render-pdf-server_20260929_1900',database='sistema_documentos_pre_renderer_qa_20260929';
(async()=>{
 // Copia aislada de comparación. Nunca se restaura sobre sistema_documentos.
 if(sql(`SELECT COUNT(*) FROM INFORMATION_SCHEMA.SCHEMATA WHERE SCHEMA_NAME='${database}'`)==='0'){
  sql('CREATE DATABASE `'+database+'` CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci');const fd=fs.openSync(path.join(backup,'mysql.sql'),'r');
  try{execFileSync(mysql+'mysql.exe',['-h',config.server||'127.0.0.1','-P',config.port||'3306','-u',config['user id']||config.user,database],{windowsHide:true,env:{...process.env,MYSQL_PWD:config.password},stdio:[fd,'pipe','pipe']});}finally{fs.closeSync(fd);}
 }
 const ids=sql('SELECT Id FROM Documento ORDER BY Id',database).split(/\r?\n/).map(Number);assert.equal(ids.length,38);const list=ids.join(',');
 for(const [table,where,order]of [['Documento',`Id IN (${list})`,'Id'],['EmisionDocumento',`DocumentoId IN (${list})`,'DocumentoId'],['DocumentoDato',`DocumentoId IN (${list})`,'DocumentoId,VariableId'],['DocumentoFirma',`DocumentoId IN (${list})`,'DocumentoId,Marcador']]){
  assert.equal(sql(`SELECT * FROM \`${table}\` WHERE ${where} ORDER BY ${order}`),sql(`SELECT * FROM \`${table}\` ORDER BY ${order}`,database),'Historical '+table+' changed');
 }
 const m=JSON.parse(fs.readFileSync(path.join(out,'functional-manifest.json'))),f=JSON.parse(fs.readFileSync(path.join(out,'fidelity-manifest.json'))),individual=JSON.parse(fs.readFileSync(path.join(out,'individual.json')));
 const newIds=[individual.id,...m.documents.map(d=>d.id),...m.lotResult.filas.map(d=>d.documentoId),...m.concurrent.map(d=>d.id),m.reissued.id,...m.recovered.map(d=>d.id),...f.documents.map(d=>d.id)];assert.equal(new Set(newIds).size,27);
 const oldSamples=sql(`SELECT d.Id FROM Documento d WHERE d.Id IN (${list}) AND Estado='VIGENTE' AND PublicacionPlantillaId=9 ORDER BY Id DESC LIMIT 2`).split(/\r?\n/).map(Number);
 const samples=[...oldSamples,...newIds].map(id=>({id,historical:ids.includes(id),path:path.join(repo,'backend/SistemaDocumentos.Api/App_Data/recursos',sql(`SELECT r.Uri FROM EmisionDocumento e JOIN Recurso r ON r.Id=e.PdfRecursoId WHERE e.DocumentoId=${id}`))}));save('qr-samples.json',samples);
 const python=path.join(process.env.USERPROFILE,'.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe');execFileSync(python,[path.join(repo,'tests/Renderer/qr-history.py'),out],{windowsHide:true,stdio:'pipe'});
 const decoded=JSON.parse(fs.readFileSync(path.join(out,'qr-decoded-private.json'))),api=await start('api',5139,{},'historical-api'),anon=await request.newContext();
 try{await api.ready();for(const q of decoded){const token=new URL(q.url).pathname.split('/').at(-1);assert.equal(token,sql(`SELECT TokenQr FROM EmisionDocumento WHERE DocumentoId=${Number(q.id)}`));const r=await anon.get('http://localhost:5139/api/validacion/documentos/'+token);assert.equal(r.status(),200);const body=await r.json();assert.equal(body.folio,sql(`SELECT Folio FROM EmisionDocumento WHERE DocumentoId=${Number(q.id)}`));}}
 finally{await anon.dispose();await api.stop();}
 save('history-qr-result.json',{historicalDocumentsUnchanged:38,historicalEmissionsDataSignaturesUnchanged:true,newDocuments:27,qrDecoded:decoded.length,historicalQrSamples:2,allTokensMatchDatabase:true,allPublicResultsMatchFolio:true,isolatedRestore:database});console.log(JSON.stringify({historicalDocumentsUnchanged:38,newDocuments:27,qrDecoded:decoded.length}));
})().catch(require('../Produccion/helpers.cjs').reportFailure);
