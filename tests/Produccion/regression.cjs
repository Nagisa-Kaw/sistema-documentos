const {fs,path,assert,execFileSync,repo,out,start,save,sql}=require('./helpers.cjs');
const qaBase=path.dirname(out),results=[];
async function run(script,directory,...args){
 const result=execFileSync('node',[path.join(repo,script),path.join(qaBase,directory),...args],{cwd:repo,encoding:'utf8',windowsHide:true,env:process.env,maxBuffer:2*1024*1024});
 fs.writeFileSync(path.join(out,path.basename(script,'.cjs')+'-'+results.length+'.txt'),result);results.push({script,result:result.trim()});console.log(script+': OK');
}
(async()=>{
 let api=await start('api',5139,{},'regression-api'),web=await start('web',5161,{},'regression-web');
 try{
  await api.ready();await web.ready();
  await run('tests/Usuarios/accounts-smoke.cjs','2026-09-28-usuarios');
  await run('tests/CicloVida/lifecycle-smoke.cjs','2026-09-22-ciclo-vida');
  await run('tests/LotesExcel/security-smoke.cjs','2026-09-18-lotes');
  await run('tests/Catalogos/persistence-ui.cjs','2026-09-28-instituciones');
  await run('tests/Firmantes/editor-regression.cjs','2026-09-21-firmantes');
  await run('tests/Produccion/operational-smoke.cjs',path.basename(out));
  await run('tests/CicloVida/persistence-ui.cjs','2026-09-22-ciclo-vida','prepare');
  await api.stop();await web.stop();
  api=await start('api',5139,{},'restarted-api');web=await start('web',5161,{},'restarted-web');await api.ready();await web.ready();
  await run('tests/CicloVida/persistence-ui.cjs','2026-09-22-ciclo-vida','verify');
  await run('tests/Usuarios/persistence-ui.cjs','2026-09-28-usuarios');
  await run('tests/Produccion/operational-smoke.cjs',path.basename(out));
  const baseline=JSON.parse(fs.readFileSync(path.join(out,'backup-manifest.json')));
  // Los hashes de todos los recursos previos permanecen iguales. La única emisión nueva es el QA de esta fase.
  const crypto=require('node:crypto');for(const row of sql('SELECT Uri,Sha256 FROM Recurso WHERE Id <= (SELECT MAX(Id) FROM `'+baseline.database+'`.Recurso)').split(/\r?\n/)){
   const [uri,sha]=row.split('\t'),old=path.join(baseline.base,'App_Data/recursos',uri),current=path.join(repo,'backend/SistemaDocumentos.Api/App_Data/recursos',uri);
   assert.deepEqual(fs.readFileSync(old),fs.readFileSync(current));assert.equal(crypto.createHash('sha256').update(fs.readFileSync(current)).digest('hex'),sha.toLowerCase());
  }
  save('regression-result.json',{runs:results,priorResourcesUnchanged:true,documentCount:Number(sql('SELECT COUNT(*) FROM Documento'))});console.log('Regresión completa, reinicio y recursos históricos: OK');
 }finally{await api.stop();await web.stop();}
})().catch(require('./helpers.cjs').reportFailure);
