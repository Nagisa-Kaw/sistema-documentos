// Regresión de pantallas final sin emitir documentos en la base principal.
const {path,out,assert,credentials,start,save,sql}=require('../Produccion/helpers.cjs');
const {chromium,request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
(async()=>{let api,web,browser;let checks=0;try{
 api=await start('api',5139,{},'lotes-main-final-api');web=await start('web',5161,{Api__BaseUrl:'http://localhost:5139'},'lotes-main-final-web');await api.ready();await web.ready();
 // Liveness no implica que el modelo EF/renderer haya terminado su arranque en frío.
 const health=await request.newContext();let ready=false;for(let i=0;i<60;i++){const r=await health.get('http://localhost:5139/health/ready',{timeout:60000});if(r.status()===200){ready=true;break;}assert.equal(r.status(),503);await new Promise(resolve=>setTimeout(resolve,1000));}assert(ready);await health.dispose();checks++;
 browser=await chromium.launch({channel:'chrome',headless:true});const context=await browser.newContext(),page=await context.newPage();const errors=[];page.on('pageerror',e=>errors.push(e.message));
 await page.goto('http://localhost:5161/Cuenta/Login');await page.locator('#Email').fill(credentials('Admin').email);await page.locator('#Password').fill(credentials('Admin').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL('http://localhost:5161/');
 const routes=['/','/Usuarios','/Auditoria','/Plantillas','/Instituciones','/TiposDocumento','/Firmantes','/Documentos','/Documentos/Masiva','/Validacion','/Configuracion','/Configuracion/Diagnostico','/Cuenta/CambiarPassword'];
 for(const route of routes){const r=await page.goto('http://localhost:5161'+route);assert.equal(r.status(),200);checks++;await page.waitForTimeout(300);}
 const r=await page.request.get('http://localhost:5139/api/configuracion/diagnostico');assert.equal(r.status(),200);const diag=await r.json();assert(diag.databaseAvailable&&!diag.pendingMigrations&&diag.rendering.available);checks++;
 assert.equal(errors.length,0);checks++;assert.equal(sql('SELECT COUNT(*) FROM Documento'),'65');checks++;
 await page.getByRole('button',{name:'Cerrar sesión',exact:true}).click();await page.waitForURL(/Cuenta\/Login/);assert.equal((await page.request.get('http://localhost:5139/api/documentos')).status(),401);checks++;
 const token=sql('SELECT TokenQr FROM EmisionDocumento ORDER BY DocumentoId LIMIT 1');const publicResult=await page.request.get('http://localhost:5139/api/validacion/documentos/'+token);assert.equal(publicResult.status(),200);checks++;
 save('main-pages-result.json',{checks,routes,loginLogout:true,publicHistoricalQr:true,diagnosticsReady:true,documentCount:65,javascriptErrors:errors});console.log('13 pantallas, login/logout, QR histórico, health/diagnóstico y 65 documentos principales conservados.');
 }finally{if(browser)await browser.close();if(api)await api.stop();if(web)await web.stop();}
})().catch(require('../Produccion/helpers.cjs').reportFailure);
