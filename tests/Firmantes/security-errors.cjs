// Pruebas locales de autorización, errores y atomicidad. Nunca imprime credenciales/tokens.
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {execFileSync}=require('node:child_process');
const {request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const repo=path.resolve(__dirname,'../..'),out=path.resolve(process.argv[2]);
assert(!out.startsWith(repo+path.sep));const m=JSON.parse(fs.readFileSync(path.join(out,'manifest.json')));
const api='http://localhost:5139',headers={'X-SistemaDocs-Request':'1'};
const secrets=Object.fromEntries(execFileSync('dotnet',['user-secrets','list','--project',path.join(repo,'backend/SistemaDocumentos.Api')],{encoding:'utf8'}).trim().split(/\r?\n/).map(s=>{const n=s.indexOf(' = ');return[s.slice(0,n),s.slice(n+3)];}));
let checks=0;
async function call(client,route,method='GET',data,status=200){const r=await client.fetch(api+route,{method,data,headers});assert.equal(r.status(),status,`${method} ${route}: ${(await r.text()).slice(0,300)}`);checks++;return status===204?null:r.json().catch(()=>null);}
(async()=>{
 for(const role of ['Anonimo','Disenador','Emisor','Consulta','Admin']){
  const client=await request.newContext();try{
   if(role!=='Anonimo')await call(client,'/api/auth/login','POST',{email:secrets[`DevelopmentUsers:${role}:Email`],password:secrets[`DevelopmentUsers:${role}:Password`]});
   const expected=role==='Anonimo'?401:role==='Admin'?200:403;
   for(const route of ['/api/firmantes',`/api/firmantes/${m.signerB}`,`/api/firmantes/${m.signerB}/historial`,`/api/firmantes/firmas/${m.firmaB}/imagen`])await call(client,route,'GET',undefined,expected);
   await call(client,'/api/firmantes/opciones','GET',undefined,role==='Anonimo'?401:role==='Consulta'?403:200);
   if(role!=='Admin'){
    await call(client,'/api/firmantes','POST',{},expected);
    await call(client,`/api/firmantes/${m.signerB}/versiones`,'POST',{},expected);
    await call(client,`/api/firmantes/${m.signerB}/estado`,'PUT',{activo:false},expected);
    await call(client,`/api/firmantes/${m.signerB}/reemplazar`,'POST',{},expected);
    const upload=await client.post(api+`/api/firmantes/${m.signerB}/firmas`,{headers,multipart:{archivo:{name:'bad.png',mimeType:'image/png',buffer:Buffer.from('bad')}}});assert.equal(upload.status(),expected);checks++;
   }
   console.log(`${role}: permisos de catálogo, versiones, imágenes y modificaciones correctos.`);
  }finally{await client.dispose();}
 }
 const admin=await request.newContext(),emisor=await request.newContext();
 try{
  for(const [client,role] of [[admin,'Admin'],[emisor,'Emisor']])await call(client,'/api/auth/login','POST',{email:secrets[`DevelopmentUsers:${role}:Email`],password:secrets[`DevelopmentUsers:${role}:Password`]});
  const baseline=(await call(admin,'/api/documentos')).length;
  const tomorrow = new Date(Date.now()+86400000).toISOString().slice(0,10);
  await call(admin,`/api/firmantes/${m.signerA}/reemplazar`,'POST',{nuevoFirmanteId:m.signerB,fecha:tomorrow},409);
  const headerless=await admin.put(api+`/api/firmantes/${m.signerB}/estado`,{data:{activo:false}});assert.equal(headerless.status(),403);checks++;
  const png=fs.readFileSync(path.join(out,'firma-qa-2.png'));
  for(const [name,mimeType,buffer] of [['firma.png','image/jpeg',png],['firma.svg','image/svg+xml',Buffer.from('<svg/>')],['firma.png','image/png',Buffer.alloc(2*1024*1024+1)],['firma.png','image/png',Buffer.from('not a PNG')]]){
   const r=await admin.post(api+`/api/firmantes/${m.signerB}/firmas`,{headers,multipart:{archivo:{name,mimeType,buffer}}});assert.equal(r.status(),400);checks++;
  }
  const prepare={publicacionPlantillaId:m.pubB,valores:{NOMBRE:'QA error sin emisión'}};
  await call(admin,`/api/firmantes/${m.signerB}/estado`,'PUT',{activo:false});
  try{await call(emisor,'/api/documentos/preparar','POST',prepare,409);}finally{await call(admin,`/api/firmantes/${m.signerB}/estado`,'PUT',{activo:true});}
  await call(emisor,'/api/documentos/preparar','POST',{...prepare,publicacionPlantillaId:m.pubA},409); // cerrado por reemplazo
  const prepared=await call(emisor,'/api/documentos/preparar','POST',prepare);
  await call(admin,`/api/firmantes/${m.signerB}/estado`,'PUT',{activo:false});
  try{await call(emisor,'/api/documentos/generar','POST',{preparacionId:prepared.preparacionId,pdfBase64:fs.readFileSync(path.join(out,'documentB.pdf')).toString('base64')},409);}
  finally{await call(admin,`/api/firmantes/${m.signerB}/estado`,'PUT',{activo:true});}
  // Solo se mueve temporalmente un recurso QA conocido; rutas absolutas comprobadas y restauración finally.
  const connection=secrets['ConnectionStrings:DefaultConnection'];const cfg=Object.fromEntries(connection.split(';').filter(Boolean).map(s=>{const i=s.indexOf('=');return[s.slice(0,i).trim().toLowerCase(),s.slice(i+1)];}));
  const mysql='C:/Program Files/MySQL/MySQL Server 8.0/bin/mysql.exe';
  const sql=s=>execFileSync(mysql,['-h','127.0.0.1','-P','3306','-u',cfg['user id']||cfg.uid||cfg.user,'-D','sistema_documentos','--batch','--skip-column-names','-e',s],{encoding:'utf8',env:{...process.env,MYSQL_PWD:cfg.password}}).trim();
  assert(Number.isSafeInteger(m.firmaB));const uri=sql(`SELECT r.Uri FROM Firma f JOIN Recurso r ON r.Id=f.RecursoId WHERE f.Id=${m.firmaB};`);assert(/^firmas\/[a-f0-9]{32}\.png$/.test(uri));
  const resourceRoot=path.resolve(repo,'backend/SistemaDocumentos.Api/App_Data/recursos/firmas');const original=path.resolve(resourceRoot,path.basename(uri));const held=path.resolve(out,'firma-qa-temporalmente-ausente.png');
  assert(original.startsWith(resourceRoot+path.sep)&&held.startsWith(out+path.sep)&&!fs.existsSync(held));fs.renameSync(original,held);
  try{await call(emisor,'/api/documentos/preparar','POST',prepare,409);}finally{fs.renameSync(held,original);}
  const versions=await call(admin,`/api/plantillas/${m.template}/versiones`);
  const source=await call(admin,`/api/plantillas/${m.template}/versiones/2`);
  const design=await call(admin,`/api/plantillas/${m.template}/versiones/2/diseno`);
  if(!versions.some(x=>x.numero===3))await call(admin,`/api/plantillas/${m.template}/versiones`,'POST',{numero:3,tipoDocumentoId:source.tipoDocumentoId,institucionVersionId:source.institucionVersionId,anchoPt:source.anchoPt,altoPt:source.altoPt,notasCambio:'Borrador QA de errores; no publicar',diseno:design,variables:source.variables.map(x=>({variableId:x.id,obligatoria:x.obligatoria}))},201);
  for(const mutation of ['missing','bad-marker','dynamic','duplicate']){
   const changed=structuredClone(design);const marker=changed.canvas.objects.find(x=>x.data?.kind==='firmante');
   if(mutation==='missing')marker.data.firmaId=999999999;
   if(mutation==='bad-marker')marker.data.marcador='';
   if(mutation==='dynamic')marker.data.modo='cargo';
   if(mutation==='duplicate')changed.canvas.objects.push(structuredClone(marker));
   await call(admin,`/api/plantillas/${m.template}/versiones/3/diseno`,'PUT',{diseno:changed});
   await call(admin,`/api/plantillas/${m.template}/versiones/3/publicar`,'POST',{},400);
  }
  await call(admin,`/api/plantillas/${m.template}/versiones/3/diseno`,'PUT',{diseno:design});
  await call(admin,`/api/plantillas/${m.template}/versiones/2/diseno`,'PUT',{diseno:design},409);
  assert.equal((await call(admin,'/api/documentos')).length,baseline);checks++;
  assert.equal(Number(sql('SELECT COUNT(*) FROM DocumentoFirma df LEFT JOIN Documento d ON d.Id=df.DocumentoId WHERE d.Id IS NULL;')),0);checks++;
  console.log('Errores: inactivo, fuera de vigencia, recurso ausente, archivo/MIME/tamaño, referencia inexistente y marcador inválido rechazados. Sin documentos parciales.');
  console.log(`Firmantes: ${checks} comprobaciones correctas; ${baseline} documentos antes y después.`);
 }finally{await admin.dispose();await emisor.dispose();}
})().catch(e=>{console.error(e.message);process.exitCode=1;});
