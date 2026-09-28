// Permisos, errores y concurrencia de catálogos. Evidencias locales; no imprime secretos.
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {execFileSync}=require('node:child_process');
const {request,chromium}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const repo=path.resolve(__dirname,'../..'),out=path.resolve(process.argv[2]);assert(!out.startsWith(repo+path.sep));
const file=path.join(out,'manifest.json'),m=JSON.parse(fs.readFileSync(file));
const api='http://localhost:5139',web='http://localhost:5161',headers={'X-SistemaDocs-Request':'1'};
const secrets=Object.fromEntries(execFileSync('dotnet',['user-secrets','list','--project',path.join(repo,'backend/SistemaDocumentos.Api')],{encoding:'utf8'}).trim().split(/\r?\n/).map(s=>{const i=s.indexOf(' = ');return[s.slice(0,i),s.slice(i+3)];}));
const creds=role=>({email:secrets[`DevelopmentUsers:${role}:Email`],password:secrets[`DevelopmentUsers:${role}:Password`]});
let checks=0;
async function call(client,route,method='GET',data,expected=200){const r=await client.fetch(api+route,{method,data,headers});const body=await r.text();assert.equal(r.status(),expected,`${method} ${route}: ${body.slice(0,200)}`);checks++;return body?JSON.parse(body):null;}
(async()=>{
 for(const role of ['Anonimo','Consulta','Emisor','Disenador','Admin']){
  const client=await request.newContext();try{
   if(role!=='Anonimo')await call(client,'/api/auth/login','POST',creds(role));
   const expected=role==='Anonimo'?401:role==='Admin'?200:403;
   for(const route of ['/api/instituciones',`/api/instituciones/${m.institution}`,`/api/instituciones/${m.institution}/versiones`,`/api/instituciones/${m.institution}/versiones/${m.logoVersion}/logo`,'/api/tipos-documento',`/api/tipos-documento/${m.typeC}`,`/api/tipos-documento/${m.typeC}/versiones`]){
    if(route.endsWith('/logo')&&role==='Admin'){assert.equal((await client.get(api+route)).status(),200);checks++;}else await call(client,route,'GET',undefined,expected);
   }
   for(const route of ['/api/catalogos/instituciones-versiones','/api/catalogos/tipos-documento'])await call(client,route,'GET',undefined,role==='Anonimo'?401:200);
   if(role!=='Admin'){
    for(const route of ['/api/instituciones',`/api/instituciones/${m.institution}/versiones`,`/api/instituciones/${m.institution}/estado`,'/api/tipos-documento',`/api/tipos-documento/${m.typeC}/versiones`,`/api/tipos-documento/${m.typeC}/estado`])await call(client,route,'POST',{},expected);
    const r=await client.post(api+`/api/instituciones/${m.institution}/logo`,{headers,multipart:{archivo:{name:'bad.png',mimeType:'image/png',buffer:Buffer.from('bad')}}});assert.equal(r.status(),expected);checks++;
   }
   console.log(`${role}: permisos correctos.`);
  }finally{await client.dispose();}
 }
 const admin=await request.newContext();await call(admin,'/api/auth/login','POST',creds('Admin'));
 try{
  const format='{PREFIJO}-{AAAA}-{CONSECUTIVO:6}',data={nombre:'QA error no debe guardarse',prefijo:'ERRQA',formato:format};
  const type={institucionId:m.institution,codigo:'ERRQA',datos:data};
  const counts={i:(await call(admin,'/api/instituciones')).length,t:(await call(admin,'/api/tipos-documento')).length};
  for(const route of ['/api/instituciones/999999999','/api/instituciones/999999999/versiones','/api/tipos-documento/999999999'])await call(admin,route,'GET',undefined,404);
  await call(admin,'/api/tipos-documento','POST',{...type,institucionId:999999999},404);
  await call(admin,'/api/tipos-documento','POST',{...type,datos:null},400);
  await call(admin,'/api/instituciones','POST',{nombre:'   '},400);
  for(const prefijo of ['bad','ÁBC','../','ABC\n','', 'A'.repeat(41)])await call(admin,'/api/tipos-documento','POST',{...type,datos:{...data,prefijo}},400);
  for(const formato of ['{PREFIJO}-{AAAA}-{CONSECUTIVO:0}','{PREFIJO}-{AAAA}-{CONSECUTIVO:13}','{CONSECUTIVO:6}','{PREFIJO}-{AAAA}-{CONSECUTIVO:6}\n','eval(code)'])await call(admin,'/api/tipos-documento','POST',{...type,datos:{...data,formato}},400);
  await call(admin,'/api/tipos-documento','POST',{...type,datos:{...data,prefijo:'CQA'}},409);
  await call(admin,'/api/tipos-documento','POST',{...type,codigo:'CQA'},409);
  await call(admin,`/api/tipos-documento/${m.typeC}/versiones`,'POST',{...data,versionEsperada:1},409);
  await call(admin,`/api/instituciones/${m.institution}/versiones`,'POST',{nombre:'QA edición desactualizada',versionEsperada:1},409);
  assert.equal((await admin.post(api+`/api/instituciones/${m.institution}/estado`,{data:{activo:false}})).status(),403);checks++;
  const png=fs.readFileSync(path.join(out,'logo-qa.png'));
  for(const [name,mimeType,buffer] of [['logo.png','image/jpeg',png],['logo.svg','image/svg+xml',Buffer.from('<svg/>')],['logo.png','image/png',Buffer.alloc(2*1024*1024+1)],['logo.png','image/png',Buffer.from('no PNG')]]){
   const r=await admin.post(api+`/api/instituciones/${m.institution}/logo`,{headers,multipart:{versionEsperada:String(m.logoVersion),archivo:{name,mimeType,buffer}}});assert.equal(r.status(),400);checks++;
  }
  const source=await call(admin,`/api/plantillas/${m.templateC}/versiones/3`),design=await call(admin,`/api/plantillas/${m.templateC}/versiones/3/diseno`);
  const draft={numero:99,tipoDocumentoId:m.typeC,institucionVersionId:m.institutionV2,anchoPt:612,altoPt:792,diseno:design,variables:source.variables.map(x=>({variableId:x.id,obligatoria:x.obligatoria}))};
  for(const [mutation,status] of [[{tipoDocumentoId:999999999},404],[{institucionVersionId:999999999},404],[{tipoDocumentoId:1},400]])await call(admin,`/api/plantillas/${m.templateC}/versiones`,'POST',{...draft,...mutation},status);
  const versions=await call(admin,`/api/plantillas/${m.templateC}/versiones`);if(!versions.some(x=>x.numero===99))await call(admin,`/api/plantillas/${m.templateC}/versiones`,'POST',draft,201);
  for(const [kind,id] of [['instituciones',m.institution],['tipos-documento',m.typeC]]){
   await call(admin,`/api/${kind}/${id}/estado`,'POST',{activo:false},204);
   try{await call(admin,`/api/plantillas/${m.templateC}/versiones/99/publicar`,'POST',{},409);await call(admin,`/api/plantillas/${m.templateC}/versiones`,'POST',{...draft,numero:100},409);const types=await call(admin,'/api/catalogos/tipos-documento');assert(!types.some(t=>t.id===m.typeC));if(kind==='instituciones'){assert(!(await call(admin,'/api/catalogos/instituciones-versiones')).some(i=>i.institucionId===m.institution));await call(admin,'/api/tipos-documento','POST',type,409);}}
   finally{await call(admin,`/api/${kind}/${id}/estado`,'POST',{activo:true},204);}
  }
  // La numeración de versiones se protege por control optimista y bloqueo entre instancias.
  if(!m.concurrentVersion){const current=await call(admin,`/api/tipos-documento/${m.typeR}`);const payload={...current.versiones[0],descripcion:'QA concurrencia administrativa',versionEsperada:current.versiones[0].numero};const results=await Promise.all([1,2].map(()=>admin.post(api+`/api/tipos-documento/${m.typeR}/versiones`,{headers,data:payload})));assert.deepEqual(results.map(r=>r.status()).sort(),[200,409]);checks+=2;m.concurrentVersion=true;fs.writeFileSync(file,JSON.stringify(m,null,2));}
  // Confirma simultáneamente dos PDF: cada transacción obtiene su emisión y folio únicos.
  if(!m.concurrentConfirm){const browser=await chromium.launch({channel:'chrome',headless:true});try{const context=await browser.newContext();await call(context.request,'/api/auth/login','POST',creds('Emisor'));const page=await context.newPage();await page.goto(web+'/Documentos');await page.waitForFunction(()=>!!window.DocumentoRenderer);const prepared=await Promise.all([1,2].map(n=>call(context.request,'/api/documentos/preparar','POST',{publicacionPlantillaId:m.pubC,valores:{NOMBRE:'QA confirmación simultánea '+n}})));const bodies=[];for(const p of prepared)bodies.push({preparacionId:p.preparacionId,pdfBase64:await page.evaluate(x=>window.DocumentoRenderer.renderPdf(x),p)});const docs=await Promise.all(bodies.map(b=>call(context.request,'/api/documentos/generar','POST',b,201)));assert.notEqual(docs[0].folio,docs[1].folio);assert.notEqual(docs[0].id,docs[1].id);m.concurrentConfirm=docs.map(d=>({id:d.id,folio:d.folio}));fs.writeFileSync(file,JSON.stringify(m,null,2));for(const d of docs){const r=await admin.get(api+`/api/documentos/${d.id}/pdf`);fs.writeFileSync(path.join(out,d.folio+'.pdf'),await r.body());}}finally{await browser.close();}}
  assert.equal((await call(admin,'/api/instituciones')).length,counts.i);assert.equal((await call(admin,'/api/tipos-documento')).length,counts.t);
  await call(admin,'/api/auth/logout','POST',{},204);await call(admin,'/api/instituciones','GET',undefined,401);
  console.log(JSON.stringify({checks,concurrentConfirm:m.concurrentConfirm,concurrentVersion:'200 + 409',security:'OK',invalidInputs:'OK',inactivePublication:'409',logout:'401'}));
 }finally{await admin.dispose();}
})().catch(e=>{console.error(e.stack);process.exitCode=1;});
