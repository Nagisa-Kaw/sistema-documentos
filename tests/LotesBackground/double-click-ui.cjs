// Doble clic real y dos sesiones independientes del propietario. Solo QA aislado.
const {fs,path,out,assert,connection,secrets,sql,start,save,credentials}=require('../Produccion/helpers.cjs');
const {chromium,request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const database='sistema_documentos_lotes_qa_20260929',base='http://localhost:5145',webBase='http://localhost:5175';
const env={ConnectionStrings__DefaultConnection:connection.replace(/database=[^;]+/i,'database='+database),Storage__RootPath:path.join(out,'storage'),DataProtection__KeysPath:path.join(out,'keys'),
 DataProtection__ProtectionMode:'Dpapi',Documentos__PublicBaseUrl:webBase,Cors__AllowedOrigins__0:webBase,Logging__LogLevel__Microsoft:'Warning'};
for(const key of Object.keys(secrets).filter(k=>/^DevelopmentUsers:[^:]+:Password$/.test(k)))if(!['Admin','Emisor','Disenador','Consulta'].includes(key.split(':')[1]))env[key.replaceAll(':','__')]='';
(async()=>{let api,web,browser;let checks=0;const file=path.join(out,'double-click-manifest.json');let manifest=fs.existsSync(file)?JSON.parse(fs.readFileSync(file)):null;
 try{api=await start('api',5145,env,'double-click-api');web=await start('web',5175,{Api__BaseUrl:base,DataProtection__KeysPath:env.DataProtection__KeysPath,DataProtection__ProtectionMode:'Dpapi'},'double-click-web');await api.ready();await web.ready();
 const health=await request.newContext();for(let i=0;i<60;i++){if((await health.get(base+'/health/ready',{timeout:60000})).status()===200)break;await new Promise(r=>setTimeout(r,1000));}await health.dispose();
 browser=await chromium.launch({channel:'chrome',headless:true});const first=await browser.newContext(),second=await browser.newContext(),a=await first.newPage(),b=await second.newPage();
 const errors=[];for(const page of [a,b])page.on('pageerror',e=>errors.push(e.message));
 async function login(page){await page.goto(webBase+'/Cuenta/Login');await page.locator('#Email').fill(credentials('Emisor').email);await page.locator('#Password').fill(credentials('Emisor').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL(webBase+'/');}
 await login(a);await login(b);
 if(!manifest){let createRequests=0,clientRowRequests=0;
  a.on('request',r=>{if(r.method()!=='POST')return;if(r.url()===base+'/api/documentos/lotes')createRequests++;if(/\/filas\/\d+\/(preparar|confirmar)/.test(r.url()))clientRowRequests++;});
  await a.goto(webBase+'/Documentos/Masiva');await a.locator('#batchPublication').selectOption('1');await a.locator('#batchFile').setInputFiles(path.join(out,'lote-real.xls'));await a.locator('#batchUpload').click();await a.locator('#batchMappingPanel').waitFor({state:'visible'});await a.locator('#batchPreview').click();await a.locator('#batchCounts').filter({hasText:'Filas válidas: 5'}).waitFor();
  const before=Number(sql('SELECT COUNT(*) FROM Lote',database));const responsePromise=a.waitForResponse(r=>r.url()===base+'/api/documentos/lotes'&&r.request().method()==='POST'),startedPromise=a.waitForResponse(r=>r.url().endsWith('/iniciar')&&r.request().method()==='POST');await a.locator('#batchGenerate').dblclick();const response=await responsePromise;assert.equal(response.status(),200);const lot=await response.json();
  manifest={id:lot.id,before,createRequests,clientRowRequests};save('double-click-manifest.json',manifest);assert.equal(createRequests,1);assert.equal(clientRowRequests,0);assert.equal(Number(sql('SELECT COUNT(*) FROM Lote',database)),before+1);checks+=3;assert.equal((await startedPromise).status(),200);
 }
 await Promise.all([a.goto(webBase+'/Documentos/Masiva?lote='+manifest.id),b.goto(webBase+'/Documentos/Masiva?lote='+manifest.id)]);
 // Una ejecución QA interrumpida antes de iniciar conserva Preparado, no vuelve a crear.
 const current=await a.request.get(base+'/api/documentos/lotes/'+manifest.id);if((await current.json()).estado==='Preparado'){await a.locator('#batchResume').waitFor({state:'visible'});await a.locator('#batchResume').click();}
 await Promise.all([a.locator('#batchProgressText').filter({hasText:'5 / 5 generados'}).waitFor({timeout:180000}),b.locator('#batchProgressText').filter({hasText:'5 / 5 generados'}).waitFor({timeout:180000})]);checks+=2;
 assert.equal(sql(`SELECT COUNT(*),COUNT(DISTINCT DocumentoId) FROM LoteDetalle WHERE LoteId='${manifest.id}' AND Estado='Exitoso'`,database),'5\t5');checks++;
 assert.equal(await a.locator('#batchProgressText').innerText(),await b.locator('#batchProgressText').innerText());assert.equal(errors.length,0);checks+=2;
 save('double-click-result.json',{checks,realDoubleClick:true,createRequests:manifest.createRequests,clientRowRequests:manifest.clientRowRequests,twoIndependentBrowserSessions:true,documents:5,uniqueDocuments:5,javascriptErrors:errors});console.log('Doble clic Web: un lote / 5 documentos; dos sesiones independientes ven el mismo resultado, sin coordinador cliente.');
 }finally{if(browser)await browser.close();if(api)await api.stop();if(web)await web.stop();}
})().catch(require('../Produccion/helpers.cjs').reportFailure);
