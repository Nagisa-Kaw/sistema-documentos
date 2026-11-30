// Sustituciones persistidas por functional.cjs: fallos no cancelan el original.
const {fs,path,assert,out,sql,credentials,save,start}=require('../Produccion/helpers.cjs');
const {request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const m=JSON.parse(fs.readFileSync(path.join(out,'functional-manifest.json'))),url='http://localhost:5139',headers={'X-SistemaDocs-Request':'1'};
const counts=()=>sql('SELECT (SELECT COUNT(*) FROM Documento),(SELECT COUNT(*) FROM EmisionDocumento),(SELECT COUNT(*) FROM Recurso),(SELECT COUNT(*) FROM DocumentoFirma)');
let checks=0;const ok=x=>{assert(x);checks++;};
async function scenario(index,env,expected){
 const api=await start('api',5139,env,'fault-'+index),client=await request.newContext();
 try{await api.ready();ok((await client.post(url+'/api/auth/login',{data:credentials('Admin')})).status()===200);
  const f=m.faults[index],before=counts();
  const r=await client.post(url+`/api/documentos/${f.source}/reemision/confirmar`,{headers,data:{idempotencia:f.operation,preparacionId:f.preparation}});
  if(r.status()!==expected)save('fault-unexpected.json',{status:r.status(),body:await r.json()});ok(r.status()===expected);ok(counts()===before);
  ok(sql(`SELECT Estado FROM Documento WHERE Id=${Number(f.source)}`)==='VIGENTE');
  const error=await r.json();ok(!/stackTrace|\\Users\\|TokenQr|SELECT /i.test(JSON.stringify(error)));
 }finally{await client.dispose();await api.stop();}
}
(async()=>{
 await scenario(0,{Rendering__ExecutablePath:'C:\\Program Files\\SistemaDocumentos-absent\\chromium.exe'},503);
 await scenario(1,{Rendering__TimeoutSeconds:'1'},504);
 const api=await start('api',5139,{},'restart-recovery'),web=await start('web',5161,{},'restart-web'),client=await request.newContext();
 try{await api.ready();await web.ready();ok((await client.post(url+'/api/auth/login',{data:credentials('Admin')})).status()===200);
  m.recovered??=[];
  for(let i=0;i<m.faults.length;i++){
   const f=m.faults[i],body={idempotencia:f.operation,preparacionId:f.preparation};
   const response=await client.post(url+`/api/documentos/${f.source}/reemision/confirmar`,{headers,data:body});
   if(response.status()!==201)save('recovery-error.json',{status:response.status(),body:await response.json()});ok(response.status()===201);const doc=await response.json();
   const replay=await client.post(url+`/api/documentos/${f.source}/reemision/confirmar`,{headers,data:body});ok(replay.status()===201);ok((await replay.json()).id===doc.id);
   ok(sql(`SELECT Estado FROM Documento WHERE Id=${Number(f.source)}`)==='CANCELADO');
   const pdf=await client.get(url+`/api/documentos/${doc.id}/pdf`);ok(pdf.status()===200);
   const token=sql(`SELECT TokenQr FROM EmisionDocumento WHERE DocumentoId=${Number(doc.id)}`),anon=await request.newContext();
   ok((await (await anon.get(url+'/api/validacion/documentos/'+token)).json()).esValido);await anon.dispose();
   m.recovered[i]={id:doc.id,folio:doc.folio};save('functional-manifest.json',m);
  }
  const old=m.documents[1],download=await client.get(url+`/api/documentos/${old.id}/pdf`);ok(Buffer.compare(await download.body(),fs.readFileSync(path.join(out,old.name+'-server.pdf')))===0);
  save('fault-restart-result.json',{checks,unavailable:503,timeout:504,noPartialRows:true,originalCancelledOnlyAfterRecovery:true,persistedSubstitutionsRecovered:2,replaySameDocument:true,oldPdfUnchanged:true});console.log(JSON.stringify({checks,unavailable:503,timeout:504,recovered:2}));
 }finally{await client.dispose();await api.stop();await web.stop();}
})().catch(require('../Produccion/helpers.cjs').reportFailure);
