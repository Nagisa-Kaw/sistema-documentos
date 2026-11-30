// Revalidación final sin volver a emitir documentos ni ejecutar pruebas de volumen.
const {fs,path,assert,execFileSync,repo,out,start,save,sql}=require('./helpers.cjs');
const qaBase=path.dirname(out),results=[];
const runs=[
 ['tests/Produccion/operational-smoke.cjs',path.basename(out)],
 ['tests/CicloVida/lifecycle-smoke.cjs','2026-09-22-ciclo-vida'],
 ['tests/LotesExcel/security-smoke.cjs','2026-09-18-lotes'],
 ['tests/Catalogos/persistence-ui.cjs','2026-09-28-instituciones'],
 ['tests/Firmantes/editor-regression.cjs','2026-09-21-firmantes']
];
(async()=>{
 const count=Number(sql('SELECT COUNT(*) FROM Documento'));
 const api=await start('api',5139,{},'final-api'),web=await start('web',5161,{},'final-web');
 try{
  await api.ready();await web.ready();
  for(const [script,directory] of runs){
   const result=execFileSync('node',[path.join(repo,script),path.join(qaBase,directory)],{cwd:repo,encoding:'utf8',windowsHide:true,env:process.env,maxBuffer:2*1024*1024});
   fs.writeFileSync(path.join(out,'final-'+path.basename(script,'.cjs')+'.txt'),result);
   results.push({script,result:result.trim()});console.log(script+': OK');
  }
  assert.equal(Number(sql('SELECT COUNT(*) FROM Documento')),count,'No emitir documentos adicionales');
  const baseline=JSON.parse(fs.readFileSync(path.join(out,'backup-manifest.json')));
  let priorResources=0;
  for(const uri of sql('SELECT Uri FROM `'+baseline.database+'`.Recurso').split(/\r?\n/)){
   assert.deepEqual(fs.readFileSync(path.join(baseline.base,'App_Data/recursos',uri)),fs.readFileSync(path.join(repo,'backend/SistemaDocumentos.Api/App_Data/recursos',uri)));priorResources++;
  }
  save('final-smoke-result.json',{runs:results,documentCount:count,additionalDocuments:0,priorResourcesUnchanged:priorResources});
  console.log(JSON.stringify({documentCount:count,additionalDocuments:0,priorResourcesUnchanged:priorResources}));
 }finally{await api.stop();await web.stop();}
})().catch(require('./helpers.cjs').reportFailure);
