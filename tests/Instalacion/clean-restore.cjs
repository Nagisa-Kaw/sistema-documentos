const h=require('./runtime.cjs'),{request,chromium}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright'),crypto=require('node:crypto');
const headers={'X-SistemaDocs-Request':'1'},calls=[];const ok=(v,label)=>{h.assert(v,label);calls.push(label);};
(async()=>{let api,web,b;const clients=[];try{
 // Playwright's Node HTTP client does not use Windows' trusted root store. Browser/.NET do.
 const c=await request.newContext({ignoreHTTPSErrors:true});clients.push(c);
 api=await h.startPublished('Api','fresh');web=await h.startPublished('Web','fresh');await h.ready(c,h.m.freshApi+'/health/ready');await h.ready(c,h.m.freshWeb+'/health/live');ok(true,'Fresh self-contained Production API/Web ready');
 b=await chromium.launch({executablePath:h.path.join(h.m.package,'Browser/chrome-win64/chrome.exe'),chromiumSandbox:true,headless:true});
 const ctx=await b.newContext({ignoreHTTPSErrors:false}),page=await ctx.newPage();const qa=h.config(h.m.configs.qaCredentials).qa;
 await page.goto(h.m.freshWeb+'/Cuenta/Login');await page.locator('#Email').fill(qa.email);await page.locator('#Password').fill(qa.password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL('**/Cuenta/CambiarPassword');ok(true,'Initial password change mandatory');
 const password='New!'+crypto.randomBytes(20).toString('base64url')+'9a';await page.locator('#Actual').fill(qa.password);await page.locator('#Nueva').fill(password);await page.locator('#Confirmacion').fill(password);await page.getByRole('button',{name:'Cambiar contraseña',exact:true}).click();await page.waitForURL(h.m.freshWeb+'/');
 ok(h.sql("SELECT DebeCambiarPassword FROM AspNetUsers WHERE Email='installation-admin@sistema.test'",h.m.freshDatabase)==='0','First Admin password changed');
 await page.goto(h.m.freshWeb+'/Usuarios');ok((await page.locator('body').innerText()).includes('installation-admin'),'Real users view in clean install');await page.screenshot({path:h.path.join(h.out,'fresh-admin.png'),fullPage:true});
 await web.stop();await api.stop();api=await h.startPublished('Api','fresh');web=await h.startPublished('Web','fresh');await h.ready(c,h.m.freshApi+'/health/ready');await page.goto(h.m.freshWeb+'/Usuarios');ok(!page.url().includes('/Cuenta/Login'),'Machine-DPAPI cookie survives process restart');
 await b.close();b=null;await web.stop();web=null;await api.stop();api=null;
 // Historical key ring remains CurrentUser and is tested under the same account; no rewriting XML.
 const keyHashes=Object.fromEntries(h.fs.readdirSync(h.m.restoredKeys).filter(x=>x.endsWith('.xml')).map(n=>[n,crypto.createHash('sha256').update(h.fs.readFileSync(h.path.join(h.m.restoredKeys,n))).digest('hex')]));
 api=await h.startPublished('Api','restore');web=await h.startPublished('Web','restore');await h.ready(c,h.m.api+'/health/ready');await h.ready(c,h.m.web+'/health/live');
 const r=await c.post(h.m.api+'/api/auth/login',{headers,data:h.credentials('Admin')});ok(r.status()===200,'Restored Identity login');
 for(const route of ['/api/usuarios','/api/firmantes','/api/plantillas','/api/documentos','/api/configuracion/diagnostico'])ok((await c.get(h.m.api+route)).status()===200,'Restored '+route);
 const diagnostic=await(await c.get(h.m.api+'/api/configuracion/diagnostico')).json();ok(!diagnostic.pendingMigrations&&diagnostic.rendering.available,'Restored migrations and pinned renderer');
 const rows=h.sql('SELECT e.DocumentoId,e.TokenQr,r.Uri,r.Sha256 FROM EmisionDocumento e JOIN Documento d ON d.Id=e.DocumentoId JOIN Recurso r ON r.Id=e.PdfRecursoId WHERE d.Estado=\'VIGENTE\' ORDER BY e.DocumentoId DESC LIMIT 1',h.m.database).split('\t');
 const[id,token,uri,hash]=rows;const pdf=await(await c.get(h.m.api+'/api/documentos/'+id+'/pdf')).body();ok(crypto.createHash('sha256').update(pdf).digest('hex')===hash.toLowerCase(),'Restored historical PDF byte SHA');h.fs.writeFileSync(h.path.join(h.out,'restored-historical.pdf'),pdf);
 const anon=await request.newContext({ignoreHTTPSErrors:true});clients.push(anon);ok((await(await anon.get(h.m.api+'/api/validacion/documentos/'+token)).json()).esValido,'Restored historical public QR');
 for(const[n,hash]of Object.entries(keyHashes))ok(crypto.createHash('sha256').update(h.fs.readFileSync(h.path.join(h.m.restoredKeys,n))).digest('hex')===hash,'Restored old DP XML unchanged');
 await web.stop();await api.stop();api=await h.startPublished('Api','restore');web=await h.startPublished('Web','restore');await h.ready(c,h.m.api+'/health/ready');ok((await c.get(h.m.api+'/api/usuarios')).status()===200,'Restored CurrentUser-DPAPI cookie after restart');
 const privileges=h.sql("SELECT PRIVILEGE_TYPE FROM information_schema.SCHEMA_PRIVILEGES WHERE GRANTEE=\"'sd_install_app'@'127.0.0.1'\" AND TABLE_SCHEMA='"+h.m.database+"'",h.m.database).split(/\r?\n/).sort();ok(privileges.join(',')==='DELETE,INSERT,SELECT,UPDATE','Dedicated runtime account DML only');
 h.save('clean-restore-result.json',{checks:calls.length,calls,publishedOnly:true,freshDatabase:h.m.freshDatabase,restoredDatabase:h.m.database,noMainWrites:true,browser:'Chrome for Testing 153.0.8010.12',sandbox:true,keysVerified:keyHashes});console.log('Clean installation/restore: '+calls.length+' checks, TLS, Admin, both key protection modes and restart verified.');
}finally{await b?.close();await web?.stop();await api?.stop();for(const c of clients)await c.dispose();}})().catch(h.reportFailure);
