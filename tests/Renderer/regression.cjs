const {fs,path,assert,execFileSync,repo,out,start,save,sql}=require('../Produccion/helpers.cjs');
const base=path.dirname(out),runs=[];
async function run(script,directory,...args){const result=execFileSync('node',[path.join(repo,script),path.join(base,directory),...args],{cwd:repo,encoding:'utf8',windowsHide:true,env:process.env,maxBuffer:2*1024*1024});fs.writeFileSync(path.join(out,path.basename(script)+'-'+runs.length+'.txt'),result);runs.push({script,result:result.trim()});console.log(script+': OK');}
(async()=>{let api=await start('api',5139,{},'regression-api'),web=await start('web',5161,{},'regression-web');try{
 await api.ready();await web.ready();
 await run('tests/Usuarios/accounts-smoke.cjs','2026-09-28-usuarios');
 await run('tests/CicloVida/lifecycle-smoke.cjs','2026-09-22-ciclo-vida');
 await run('tests/LotesExcel/security-smoke.cjs','2026-09-18-lotes');
 await run('tests/Catalogos/persistence-ui.cjs','2026-09-28-instituciones');
 await run('tests/Firmantes/editor-regression.cjs','2026-09-21-firmantes');
 // Reutiliza documento QA existente de producción; no emite otro para la regresión.
 await run('tests/Produccion/operational-smoke.cjs','2026-09-29-produccion');
 await run('tests/CicloVida/persistence-ui.cjs','2026-09-22-ciclo-vida','prepare');
 await api.stop();await web.stop();api=await start('api',5139,{},'regression-restart-api');web=await start('web',5161,{},'regression-restart-web');await api.ready();await web.ready();
 await run('tests/CicloVida/persistence-ui.cjs','2026-09-22-ciclo-vida','verify');
 await run('tests/Usuarios/persistence-ui.cjs','2026-09-28-usuarios');
 const backup='C:/Users/Jorge/Documents/SistemaDocumentos/RespaldosBD/pre-render-pdf-server_20260929_1900',baseline=JSON.parse(fs.readFileSync(path.join(backup,'baseline.json'))),crypto=require('node:crypto');
 for(const r of baseline.resources){const current=fs.readFileSync(path.join(repo,'backend/SistemaDocumentos.Api/App_Data/recursos',r.uri));assert.deepEqual(current,fs.readFileSync(path.join(backup,'App_Data/recursos',r.uri)));assert.equal(crypto.createHash('sha256').update(current).digest('hex'),r.sha.toLowerCase());const stored=sql(`SELECT Sha256,Uri,Bytes FROM Recurso WHERE Id=${Number(r.id)}`).split('\t');assert.equal(stored[0],r.sha);assert.equal(stored[1],r.uri);assert.equal(Number(stored[2]),r.bytes);}
 save('regression-result.json',{runs,historicalResourcesUnchanged:baseline.resources.length,documentCount:Number(sql('SELECT COUNT(*) FROM Documento'))});console.log('Reinicio y 64 recursos históricos: OK');
 }finally{await api.stop();await web.stop();}})().catch(require('../Produccion/helpers.cjs').reportFailure);
