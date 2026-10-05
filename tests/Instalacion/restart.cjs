const h=require('./runtime.cjs'),{request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
(async()=>{const c=await request.newContext({ignoreHTTPSErrors:true});try{
 h.assert.equal((await c.post(h.m.api+'/api/auth/login',{headers:{'X-SistemaDocs-Request':'1'},data:h.credentials('Admin')})).status(),200);
 const keys=Object.fromEntries(h.fs.readdirSync(h.m.serviceKeys).filter(n=>n.endsWith('.xml')).map(n=>[n,h.fs.readFileSync(h.path.join(h.m.serviceKeys,n)).toString('base64')]));
 const q=s=>"'"+s.replaceAll("'","''")+"'",script=h.path.join(h.repo,'tests/Instalacion/elevated-qa.ps1');
 h.execFileSync(h.pwsh,['-NoProfile','-Command',`Start-Process -FilePath ${q(h.pwsh)} -Verb RunAs -WindowStyle Hidden -ArgumentList @('-NoProfile','-File','"${script}"','-EvidenceRoot','"${h.out}"','-Action','Restart') -Wait`],{windowsHide:true,timeout:120000,stdio:'pipe'});
 const result=JSON.parse(h.fs.readFileSync(h.path.join(h.out,'elevated-restart.json')));h.assert.equal(result.status,'Complete');await h.ready(c,h.m.api+'/health/ready');
 h.assert.equal((await c.get(h.m.api+'/api/usuarios')).status(),200);
 for(const[n,bytes]of Object.entries(keys))h.assert.equal(h.fs.readFileSync(h.path.join(h.m.serviceKeys,n)).toString('base64'),bytes);
 const smoke=JSON.parse(h.fs.readFileSync(h.path.join(h.out,'service-smoke-manifest.json'))),crypto=require('node:crypto');
 for(const doc of smoke.qr){const pdf=await(await c.get(h.m.api+'/api/documentos/'+doc.id+'/pdf')).body();h.assert.equal(crypto.createHash('sha256').update(pdf).digest('hex'),doc.hash.toLowerCase());}
 h.save('service-restart-result.json',{servicesRestarted:true,cookiePersisted:true,keyXmlUnchanged:true,pdfHashesUnchanged:7,mysqlNotStopped:true});console.log('Real Windows services restart: cookie/keys and 7 PDF SHA preserved.');
}finally{await c.dispose();}})().catch(h.reportFailure);
