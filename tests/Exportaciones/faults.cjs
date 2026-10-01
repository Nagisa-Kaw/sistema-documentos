// Fallos SOLO en copia efímera del storage; nunca modifica los recursos históricos.
const h=require('../Produccion/helpers.cjs'),{request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const m=JSON.parse(h.fs.readFileSync(h.path.join(h.out,'export-manifest.json'))),e=JSON.parse(h.fs.readFileSync(h.path.join(h.out,'export-expected-private.json')));
const root=h.path.join(h.out,'storage-faults'),relative=h.path.relative(m.storage,e.sample.path);
h.assert(!relative.startsWith('..')&&!h.path.isAbsolute(relative));
const copy=h.path.join(root,relative);h.fs.mkdirSync(h.path.dirname(copy),{recursive:true});h.fs.copyFileSync(e.sample.path,copy);
const qa=m.database,env={ConnectionStrings__DefaultConnection:h.connection.replace(/database=[^;]+/i,'database='+qa),Storage__RootPath:root,
 DataProtection__KeysPath:h.path.resolve(h.out,'../2026-09-29-lotes-background/keys'),DataProtection__ProtectionMode:'Dpapi',Lotes__WorkerEnabled:'false'};
(async()=>{let api,client;let checks=0;try{
 api=await h.start('api',5148,env,'export-faults-api');await api.ready();client=await request.newContext();
 h.assert.equal((await client.post('http://localhost:5148/api/auth/login',{data:h.credentials('Emisor'),headers:{'X-SistemaDocs-Request':'1'}})).status(),200);
 const get=route=>client.get('http://localhost:5148/api/documentos/'+route);
 h.assert.equal((await get(m.documentId+'/pdf')).status(),200);checks++;
 const bytes=h.fs.readFileSync(copy);bytes[bytes.length-20]^=1;h.fs.writeFileSync(copy,bytes);
 for(const ext of ['pdf','png','jpg']){const r=await get(m.documentId+'/'+ext);h.assert.equal(r.status(),409);h.assert(!(await r.text()).includes(root));checks++;}
 // Se mueve únicamente la copia QA, no se borra el original ni ningún backup.
 h.fs.renameSync(copy,copy+'.alterado-qa');
 for(const ext of ['pdf','png','jpg']){h.assert.equal((await get(m.documentId+'/'+ext)).status(),404);checks++;}
 h.assert.equal((await get('9223372036854775806/png')).status(),404);checks++;
 h.assert.equal((await get('no-es-id/png')).status(),404);checks++;
 const temp=h.path.join(root,'.temporary','exportaciones');h.assert(!h.fs.existsSync(temp)||h.fs.readdirSync(temp).length===0);checks++;
 h.fs.copyFileSync(e.sample.path,copy);h.assert.equal((await get(m.documentId+'/pdf')).status(),200);checks++;
 h.save('export-faults-result.json',{checks,wrongHash409:true,missingPdf404:true,invalidId404:true,originalStorageUntouched:true});
 console.log('Fallos: '+checks+' comprobaciones, sin alterar el storage original.');
 }finally{if(client)await client.dispose();if(api)await api.stop();}})().catch(h.reportFailure);
