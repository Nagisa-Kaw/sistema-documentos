const {fs,path,assert,out,sql,credentials,save,start,pause}=require('../Produccion/helpers.cjs');
const {chromium,request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const crypto=require('node:crypto'),apiUrl='http://localhost:5139',webUrl='http://localhost:5161',h={'X-SistemaDocs-Request':'1'};
(async()=>{
 const api=await start('api',5139,{},'renderer-api'),web=await start('web',5161,{},'renderer-web');
 let browser;let checks=0;
 const check=v=>{if(!v)console.error('Falló comprobación '+(checks+1));assert(v);checks++;};
 try{
  await api.ready();await web.ready();
  for(let i=0;i<80;i++){if((await fetch(apiUrl+'/health/ready')).status===200)break;await pause(500);}
  const admin=await request.newContext();check((await admin.post(apiUrl+'/api/auth/login',{data:credentials('Admin')})).status()===200);
  const call=async(p,data)=>admin.post(apiUrl+p,{data,headers:h});
  const diagnostics=await (await admin.get(apiUrl+'/api/configuracion/diagnostico')).json();check(diagnostics.rendering.available);save('renderer-status-initial.json',diagnostics.rendering);
  // No confundir una nueva preparación de ataques con la referencia de un PDF ya emitido.
  const originalPath=path.join(out,'individual-prepared.json'),previousPath=path.join(out,'prepared.json');
  const previous=fs.existsSync(originalPath)?JSON.parse(fs.readFileSync(originalPath)):fs.existsSync(previousPath)?JSON.parse(fs.readFileSync(previousPath)):null;
  const p=await (await call('/api/documentos/preparar',{publicacionPlantillaId:9,valores:{NOMBRE:'QA PDF oficial servidor'}})).json();
  save('prepared.json',p);
  const before=sql('SELECT (SELECT COUNT(*) FROM Documento),(SELECT COUNT(*) FROM Recurso),(SELECT COUNT(*) FROM DocumentoFirma)');
  for(const [name,value] of Object.entries({pdfBase64:'JVBERi1mYWtl',folio:'FALSO',qr:'https://untrusted.test',firma:'fake',html:'<script>bad()</script>'})){
   check((await call('/api/documentos/generar',{preparacionId:p.preparacionId,[name]:value})).status()===400);check(sql('SELECT (SELECT COUNT(*) FROM Documento),(SELECT COUNT(*) FROM Recurso),(SELECT COUNT(*) FROM DocumentoFirma)')===before);
  }
  const file=path.join(out,'individual.json');let doc;
  let comparisonPreparation;
  if(fs.existsSync(file)){doc=JSON.parse(fs.readFileSync(file));assert(previous?.folio===doc.folio,'Conservar preparación original para comparación QA');comparisonPreparation=previous;}else{const r=await call('/api/documentos/generar',{preparacionId:p.preparacionId});if(r.status()!==201)save('generation-error.json',await r.json());check(r.status()===201);doc=await r.json();save('individual.json',doc);comparisonPreparation=p;const replay=await call('/api/documentos/generar',{preparacionId:p.preparacionId});check(replay.status()===201);check((await replay.json()).id===doc.id);}
  save('individual-prepared.json',comparisonPreparation);
  const pdf=await admin.get(apiUrl+`/api/documentos/${doc.id}/pdf`);check(pdf.status()===200);fs.writeFileSync(path.join(out,'individual-server.pdf'),await pdf.body());
  const row=sql(`SELECT r.Sha256,e.TokenQr FROM EmisionDocumento e JOIN Recurso r ON r.Id=e.PdfRecursoId WHERE e.DocumentoId=${Number(doc.id)}`).split('\t');check(crypto.createHash('sha256').update(await pdf.body()).digest('hex')===row[0].toLowerCase());
  const anon=await request.newContext();check((await (await anon.get(apiUrl+'/api/validacion/documentos/'+row[1])).json()).esValido);check((await (await anon.get(apiUrl+'/api/validacion/codigos/'+doc.codigoValidacion)).json()).esValido);
  for(const role of ['Anonimo','Disenador','Consulta','Emisor','Admin']){const client=await request.newContext();if(role!=='Anonimo')await client.post(apiUrl+'/api/auth/login',{data:credentials(role)});const r=await client.post(apiUrl+'/api/documentos/preparar',{data:{publicacionPlantillaId:9,valores:{NOMBRE:'QA rol render'}},headers:h});check(r.status()===(role==='Anonimo'?401:['Disenador','Consulta'].includes(role)?403:200));await client.dispose();}
  browser=await chromium.launch({channel:'chrome',headless:true});const context=await browser.newContext(),page=await context.newPage();
  await page.goto(webUrl+'/Cuenta/Login');await page.locator('#Email').fill(credentials('Admin').email);await page.locator('#Password').fill(credentials('Admin').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL(webUrl+'/');
  await page.goto(webUrl+'/Documentos');await page.waitForFunction(()=>!!window.DocumentoRenderer);
  fs.writeFileSync(path.join(out,'individual-client-comparison.pdf'),Buffer.from(await page.evaluate(p=>DocumentoRenderer.renderPdf(p),comparisonPreparation),'base64'));
  await page.goto(webUrl+'/Configuracion/Diagnostico');await page.screenshot({path:path.join(out,'diagnostico-renderer.png'),fullPage:true});
  save('smoke-result.json',{checks,document:doc.folio,renderer:'server',publicValidation:true,shaVerified:true});console.log(JSON.stringify({checks,folio:doc.folio,renderer:'server',publicValidation:true}));
 }finally{if(browser)await browser.close();await api.stop();await web.stop();}
})().catch(require('../Produccion/helpers.cjs').reportFailure);
