// QA local: crea muestras expresas una sola vez; manifest y evidencias siempre fuera del repo.
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict'),crypto=require('node:crypto');
const {execFileSync}=require('node:child_process');
const {chromium,request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const repo=path.resolve(__dirname,'../..'),out=path.resolve(process.argv[2]);
assert(!out.startsWith(repo+path.sep));fs.mkdirSync(out,{recursive:true});
const file=path.join(out,'manifest.json'),m=fs.existsSync(file)?JSON.parse(fs.readFileSync(file)):{};
const save=()=>fs.writeFileSync(file,JSON.stringify(m,null,2));
const api='http://localhost:5139',web='http://localhost:5161',headers={'X-SistemaDocs-Request':'1'};
const secrets=Object.fromEntries(execFileSync('dotnet',['user-secrets','list','--project',path.join(repo,'backend/SistemaDocumentos.Api')],{encoding:'utf8'}).trim().split(/\r?\n/).map(s=>{const n=s.indexOf(' = ');return[s.slice(0,n),s.slice(n+3)];}));
const credentials=role=>({email:secrets[`DevelopmentUsers:${role}:Email`],password:secrets[`DevelopmentUsers:${role}:Password`]});
const cfg=Object.fromEntries(secrets['ConnectionStrings:DefaultConnection'].split(';').filter(x=>x.includes('=')).map(s=>{const n=s.indexOf('=');return[s.slice(0,n).trim().toLowerCase(),s.slice(n+1)];}));
const sql=q=>execFileSync('C:/Program Files/MySQL/MySQL Server 8.0/bin/mysql.exe',['-h','127.0.0.1','-P','3306','-u',cfg['user id']||cfg.uid||cfg.user,'-D','sistema_documentos','--batch','--skip-column-names','-e',q],{encoding:'utf8',env:{...process.env,MYSQL_PWD:cfg.password}}).trim();
let checks=0;
async function call(client,route,method='GET',data,expected=200){const r=await client.fetch(api+route,{method,data,headers});assert.equal(r.status(),expected,`${method} ${route.replace(/[a-f0-9]{48,}/g,'[codigo]')}: HTTP ${r.status()} ${(await r.text()).slice(0,250)}`);checks++;return expected===204?null:r.json();}
const sha=b=>crypto.createHash('sha256').update(b).digest('hex');
const format='{PREFIJO}-{AAAA}-{CONSECUTIVO:6}';
(async()=>{
 const browser=await chromium.launch({channel:'chrome',headless:true});
 try{
  const ctx=await browser.newContext({viewport:{width:1440,height:1000}}),page=await ctx.newPage(),errors=[];
  page.on('pageerror',e=>errors.push(e.message));
  await page.goto(web+'/Cuenta/Login');await page.locator('#Email').fill(credentials('Admin').email);await page.locator('#Password').fill(credentials('Admin').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL(web+'/');
  const admin=ctx.request,emisor=await request.newContext(),anon=await request.newContext();
  await call(emisor,'/api/auth/login','POST',credentials('Emisor'));
  const ready=async route=>{await page.goto(web+route);await page.locator('#catalogApp[aria-busy="false"]').waitFor();};
  const institutionData={nombre:'Instituto de Pruebas Documentales',siglas:'IPD',direccion:'Domicilio QA',correo:'qa@example.invalid',telefono:null};
  if(!m.institution){
   await ready('/Instituciones');await page.locator('#catalogNew').click();await page.locator('#catalogName').fill(institutionData.nombre);await page.locator('#catalogAcronym').fill('IPD');await page.locator('#catalogAddress').fill(institutionData.direccion);await page.locator('#catalogEmail').fill(institutionData.correo);
   const wait=page.waitForResponse(r=>r.url()===api+'/api/instituciones'&&r.request().method()==='POST');await page.locator('#catalogSave').click();const r=await wait;assert.equal(r.status(),201,await r.text());const d=await r.json();m.institution=d.id;m.institutionV1=d.versiones[0].id;save();
  }
  if(!m.typeC){
   await ready('/TiposDocumento');await page.locator('#catalogNew').click();await page.locator('#catalogInstitution').selectOption(String(m.institution));await page.locator('#catalogCode').fill('CQA');await page.locator('#catalogName').fill('Constancia QA');await page.locator('#catalogPrefix').fill('CQA');
   const wait=page.waitForResponse(r=>r.url()===api+'/api/tipos-documento'&&r.request().method()==='POST');await page.locator('#catalogSave').click();const r=await wait;assert.equal(r.status(),201,await r.text());m.typeC=(await r.json()).id;save();
  }
  if(!m.typeR){m.typeR=(await call(admin,'/api/tipos-documento','POST',{institucionId:m.institution,codigo:'RQA',datos:{nombre:'Reconocimiento QA',prefijo:'RQA',formato:format}},201)).id;save();}
  const signerDir=path.join(out,'../2026-09-21-firmantes');
  const signer=async(key,version,from)=>{
   if(!m['signer'+key]){const route=from?`/api/firmantes/${from}/versiones`:'/api/firmantes';m['signer'+key]=(await call(admin,route,'POST',{nombre:'Director QA IPD',institucionVersionId:version,cargo:'Director de prueba',inicio:'2026-01-01'})).id;save();}
   if(!m['firma'+key]){const r=await admin.post(api+`/api/firmantes/${m['signer'+key]}/firmas`,{headers,multipart:{archivo:{name:'firma-qa.png',mimeType:'image/png',buffer:fs.readFileSync(path.join(signerDir,'firma-qa-2.png'))},sello:{name:'sello-qa.png',mimeType:'image/png',buffer:fs.readFileSync(path.join(signerDir,'sello-qa.png'))}}});assert.equal(r.status(),200,await r.text());m['firma'+key]=(await r.json()).id;save();}
  };
  await signer('A',m.institutionV1);
  const source=(await call(admin,'/api/documentos/publicaciones')).find(x=>x.plantilla==='Constancia QR - prueba de ciclo');assert(source);
  const original=await call(admin,`/api/plantillas/${source.plantillaId}/versiones/${source.version}/diseno`);
  const vars=await call(admin,'/api/catalogos/variables');
  const keys=['NOMBRE','FOLIO','QR','INSTITUCION','SIGLAS_INSTITUCION','TIPO_DOCUMENTO'];
  const design=firma=>{const d=structuredClone(original),qr=structuredClone(d.canvas.objects.find(x=>x.data?.kind==='qr'));assert(qr);qr.left=420;qr.top=570;qr.scaleX=140/qr.width;qr.scaleY=140/qr.height;
   d.canvas.objects=['DOCUMENTO QA · SIN VALIDEZ OFICIAL','{{INSTITUCION}}','{{SIGLAS_INSTITUCION}} · {{TIPO_DOCUMENTO}}','{{NOMBRE}}','{{FOLIO}}'].map((text,i)=>({type:'Textbox',left:60,top:60+i*65,width:495,fontFamily:'Arial',fontSize:i===0?20:18,fill:'#1f2937',text,scaleX:1,scaleY:1,originX:'left',originY:'top'}));
   d.canvas.objects.push(qr,{type:'Group',left:65,top:460,width:300,height:160,originX:'left',originY:'top',scaleX:1,scaleY:1,objects:[{type:'Rect',left:0,top:0,originX:'center',originY:'center',width:300,height:160,fill:'#f8fafc',strokeWidth:0}],data:{kind:'firmante',modo:'fijo',marcador:'FIRMA_DIRECTOR',firmaId:firma,mostrarFirma:true,mostrarNombre:true,mostrarCargo:true,mostrarInstitucion:false,mostrarSello:true,firmanteFontSize:13,firmanteColor:'#1f2937'}});return d;};
  const versionBody=(numero,type,version,firma)=>({numero,tipoDocumentoId:type,institucionVersionId:version,anchoPt:612,altoPt:792,notasCambio:'QA historial de catálogos',diseno:design(firma),variables:vars.filter(v=>keys.includes(v.clave)).map(v=>({variableId:v.id,obligatoria:true}))});
  const publish=async(key,number,type,version,firma)=>{
   const templateKey=type===m.typeR?'templateR':'templateC';
   if(!m[templateKey]){m[templateKey]=(await call(admin,'/api/plantillas','POST',{nombre:`Catálogos QA ${templateKey} 2026-09-28`,descripcion:'Solo prueba local institucional'},201)).id;save();}
   if(!m[key]){const t=m[templateKey],versions=await call(admin,`/api/plantillas/${t}/versiones`);if(!versions.some(x=>x.numero===number))await call(admin,`/api/plantillas/${t}/versiones`,'POST',versionBody(number,type,version,firma),201);m[key]=(await call(admin,`/api/plantillas/${t}/versiones/${number}/publicar`,'POST',{},201)).id;save();}
  };
  await publish('pubA',1,m.typeC,m.institutionV1,m.firmaA);await publish('pubR',1,m.typeR,m.institutionV1,m.firmaA);
  await page.goto(web+'/Documentos');await page.waitForFunction(()=>!!window.DocumentoRenderer&&!!window.fabric?.StaticCanvas);
  const render=p=>page.evaluate(x=>window.DocumentoRenderer.renderPdf(x),p);
  const prepare=(publication,name)=>call(emisor,'/api/documentos/preparar','POST',{publicacionPlantillaId:publication,valores:{NOMBRE:name}});
  const confirm=async(key,p)=>{const pdfBase64=await render(p);const d=await call(emisor,'/api/documentos/generar','POST',{preparacionId:p.preparacionId,pdfBase64},201);m[key]={id:d.id,folio:d.folio};save();};
  const emit=async(key,pub)=>{if(!m[key])await confirm(key,await prepare(pub,'Beneficiario QA '+key));};
  const pdf=async doc=>{const r=await admin.get(api+`/api/documentos/${doc.id}/pdf`);assert.equal(r.status(),200);const bytes=await r.body();fs.writeFileSync(path.join(out,doc.folio+'.pdf'),bytes);return sha(bytes);};
  const valid=async(doc,institution)=>{const d=await call(admin,`/api/documentos/${doc.id}`);const token=sql(`SELECT TokenQr FROM EmisionDocumento WHERE DocumentoId=${Number(doc.id)}`);const q=await call(anon,'/api/validacion/documentos/'+token),c=await call(anon,'/api/validacion/codigos/'+d.codigoValidacion);assert.deepEqual(q,c);assert.equal(q.esValido,true);assert.equal(q.institucion,institution);assert.equal(q.folio,doc.folio);assert.equal((await call(admin,`/api/documentos/${doc.id}/firmas`)).length,1);return{token,code:d.codigoValidacion};};
  await emit('documentA',m.pubA);
  const hashA=await pdf(m.documentA);if(!m.hashA){m.hashA=hashA;m.signaturesA=await call(admin,`/api/documentos/${m.documentA.id}/firmas`);save();}assert.equal(hashA,m.hashA);
  if(!m.concurrent){const prepared=await Promise.all([prepare(m.pubA,'QA concurrente 1'),prepare(m.pubA,'QA concurrente 2'),prepare(m.pubR,'QA reconocimiento')]);assert.equal(new Set(prepared.map(p=>p.folio)).size,3);for(const [i,p] of prepared.entries())await confirm('concurrent'+i,p);m.concurrent=true;save();}
  assert.deepEqual([m.documentA.folio,m.concurrent0.folio,m.concurrent1.folio].sort(),['CQA-2026-000001','CQA-2026-000002','CQA-2026-000003']);assert.equal(m.concurrent2.folio,'RQA-2026-000001');
  console.log('Folios independientes y preparación concurrente: OK.');
  if(!m.institutionV2){const d=await call(admin,`/api/instituciones/${m.institution}/versiones`,'POST',{...institutionData,nombre:institutionData.nombre+' A.C.',versionEsperada:1});m.institutionV2=d.versiones[0].id;save();}
  await signer('B',m.institutionV2,m.signerA);await publish('pubB',2,m.typeC,m.institutionV2,m.firmaB);await emit('documentB',m.pubB);
  await valid(m.documentA,institutionData.nombre);await valid(m.documentB,institutionData.nombre+' A.C.');
  if(!m.typeV2){const pending=await prepare(m.pubB,'QA preparada antes del cambio de prefijo');const d=await call(admin,`/api/tipos-documento/${m.typeC}/versiones`,'POST',{nombre:'Constancia QA actualizada',descripcion:'Nueva configuración futura',prefijo:'CQAN',formato:format,versionEsperada:1});m.typeV2=d.versiones[0].id;save();await confirm('preparedBeforeChange',pending);}
  await publish('pubC',3,m.typeC,m.institutionV2,m.firmaB);await emit('documentD',m.pubC);assert(m.documentD.folio.startsWith('CQAN-2026-'));assert(m.preparedBeforeChange.folio.startsWith('CQA-2026-'));
  const publications=await call(admin,'/api/documentos/publicaciones');assert.equal(publications.find(p=>p.id===m.pubA).tipoDocumento,'Constancia QA');assert.equal(publications.find(p=>p.id===m.pubC).tipoDocumento,'Constancia QA actualizada');
  for(const key of ['documentA','documentB','preparedBeforeChange','documentD','concurrent0','concurrent1','concurrent2'])await pdf(m[key]);
  console.log('Institución v1/v2 y prefijo histórico/nuevo: OK.');
  if(!m.lot){const upload=await emisor.post(api+'/api/documentos/lotes/importaciones',{headers,multipart:{archivo:{name:'qa-5.xlsx',mimeType:'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',buffer:fs.readFileSync(path.join(out,'../2026-09-18-lotes/lote-5.xlsx'))}}});assert.equal(upload.status(),200);const imp=await upload.json(),config={importacionId:imp.id,hoja:imp.hojas[0].nombre,publicacionPlantillaId:m.pubC,mapeo:{NOMBRE:0}};const preview=await call(emisor,'/api/documentos/lotes/preview','POST',config);assert.equal(preview.validas,5);m.lot=(await call(emisor,'/api/documentos/lotes','POST',{idempotencia:crypto.randomUUID(),configuracion:config,soloValidas:false})).id;save();}
  let lot=await call(emisor,`/api/documentos/lotes/${m.lot}`);
  for(const row of lot.filas.filter(r=>!r.documentoId)){const p=await call(emisor,`/api/documentos/lotes/${m.lot}/filas/${row.fila}/preparar`,'POST',{});assert(p.preparado);const pdfBase64=await render(p.preparado);await call(emisor,`/api/documentos/lotes/${m.lot}/filas/${row.fila}/confirmar`,'POST',{preparacionId:p.preparado.preparacionId,pdfBase64});}
  lot=await call(emisor,`/api/documentos/lotes/${m.lot}`);assert.equal(lot.exitosas,5);m.batch=lot.filas.map(r=>({id:r.documentoId,folio:r.folio}));save();
  for(const d of m.batch){await valid(d,institutionData.nombre+' A.C.');await pdf(d);}
  const zip=await emisor.get(api+`/api/documentos/lotes/${m.lot}/pdfs.zip`);assert.equal(zip.status(),200);fs.writeFileSync(path.join(out,'lote-qa.zip'),await zip.body());
  const retry=await call(emisor,`/api/documentos/lotes/${m.lot}/filas/2/preparar`,'POST',{});assert(retry.documentoId);assert(!retry.preparado);
  if(!m.reissued){m.reissueKey??=crypto.randomUUID();save();const p=await call(admin,`/api/documentos/${m.documentA.id}/reemision/preparar`,'POST',{idempotencia:m.reissueKey,publicacionPlantillaId:m.pubC,valores:{NOMBRE:'QA reemisión institucional'},motivo:'ErrorDatos',confirmado:true});assert(p.preparado);const d=await call(admin,`/api/documentos/${m.documentA.id}/reemision/confirmar`,'POST',{idempotencia:m.reissueKey,preparacionId:p.preparado.preparacionId,pdfBase64:await render(p.preparado)},201);m.reissued={id:d.id,folio:d.folio};save();}
  await valid(m.reissued,institutionData.nombre+' A.C.');await pdf(m.reissued);assert.notEqual(m.reissued.folio,m.documentA.folio);assert.equal(await pdf(m.documentA),m.hashA);assert.deepEqual(await call(admin,`/api/documentos/${m.documentA.id}/firmas`),m.signaturesA);
  const history=await call(admin,`/api/documentos/${m.documentA.id}/historial`);assert(history.relaciones.some(r=>r.documentoDestinoId===m.reissued.id));
  console.log('Excel 5 filas, ZIP, idempotencia y reemisión con nueva institución: OK.');
  for(const [kind,id] of [['instituciones',m.institution],['tipos-documento',m.typeC]]){
   const p=await prepare(m.pubC,'QA confirmación bloqueada por catálogo');const before=Number(sql('SELECT COUNT(*) FROM Documento'));
   await call(admin,`/api/${kind}/${id}/estado`,'POST',{activo:false},204);
   try{await call(emisor,'/api/documentos/preparar','POST',{publicacionPlantillaId:m.pubC,valores:{NOMBRE:'QA inactivo'}},409);await call(emisor,'/api/documentos/generar','POST',{preparacionId:p.preparacionId,pdfBase64:fs.readFileSync(path.join(out,m.documentD.folio+'.pdf')).toString('base64')},409);await valid(m.documentA,institutionData.nombre);assert(!(await call(emisor,'/api/documentos/publicaciones')).some(x=>x.id===m.pubC));assert.equal(Number(sql('SELECT COUNT(*) FROM Documento')),before);}
   finally{await call(admin,`/api/${kind}/${id}/estado`,'POST',{activo:true},204);}
  }
  if(!m.logoVersion){
   const png=await page.evaluate(()=>{const c=document.createElement('canvas');c.width=400;c.height=140;const g=c.getContext('2d');g.fillStyle='#193e70';g.fillRect(0,0,400,140);g.fillStyle='white';g.font='bold 36px Arial';g.fillText('IPD · LOGO QA',35,70);g.font='18px Arial';g.fillText('SIN VALIDEZ OFICIAL',75,110);return c.toDataURL('image/png').split(',')[1];});fs.writeFileSync(path.join(out,'logo-qa.png'),Buffer.from(png,'base64'));
   await ready('/Instituciones');await page.locator(`[data-detail="${m.institution}"]`).click();await page.locator('#catalogHistoryModal.show').waitFor();await page.locator('#catalogLogo').setInputFiles(path.join(out,'logo-qa.png'));const wait=page.waitForResponse(r=>r.url().endsWith(`/api/instituciones/${m.institution}/logo`)&&r.request().method()==='POST');await page.locator('#catalogUpload').click();const r=await wait;assert.equal(r.status(),200,await r.text());m.logoVersion=(await r.json()).versiones[0].numero;save();
  }
  const inst=await call(admin,`/api/instituciones/${m.institution}`);assert.equal(inst.versiones.find(v=>v.numero===1).nombre,institutionData.nombre);assert(!inst.versiones.find(v=>v.numero===1).tieneLogo);assert(!inst.versiones.find(v=>v.numero===2).tieneLogo);assert(inst.versiones.find(v=>v.numero===m.logoVersion).tieneLogo);
  const image=await admin.get(api+`/api/instituciones/${m.institution}/versiones/${m.logoVersion}/logo`);assert.equal(image.status(),200);assert.equal(sha(await image.body()),sha(fs.readFileSync(path.join(out,'logo-qa.png'))));
  for(const [route,name] of [['/Instituciones','instituciones'],['/TiposDocumento','tipos-documento']]){await ready(route);await page.locator('#catalogSearch').fill(name==='instituciones'?'IPD':'CQA');await page.screenshot({path:path.join(out,name+'.png'),fullPage:true});await page.locator(`[data-detail="${name==='instituciones'?m.institution:m.typeC}"]`).click();await page.waitForTimeout(400);await page.screenshot({path:path.join(out,name+'-historial.png'),fullPage:true});await page.setViewportSize({width:390,height:844});await page.waitForTimeout(400);assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));await page.screenshot({path:path.join(out,name+'-mobile.png'),fullPage:true});await page.setViewportSize({width:1440,height:1000});}
  const publicCodes=await valid(m.documentA,institutionData.nombre),publicContext=await browser.newContext(),publicPage=await publicContext.newPage();await publicPage.goto(web+'/Validacion/Documento/'+publicCodes.token);await publicPage.getByText('Documento válido',{exact:true}).waitFor();await publicPage.getByText(institutionData.nombre,{exact:true}).waitFor();await publicPage.screenshot({path:path.join(out,'qr-institucion-historica.png'),fullPage:true});await publicContext.close();
  assert.equal(sql('SELECT COUNT(*) FROM (SELECT Folio FROM EmisionDocumento GROUP BY Folio HAVING COUNT(*)>1) d'),'0');
  assert(Number(sql(`SELECT COUNT(*) FROM Bitacora WHERE Entidad='Institucion' AND EntidadId='${m.institution}'`))>=4);
  assert.deepEqual(errors,[]);m.verifiedAt=new Date().toISOString();save();console.log(JSON.stringify({checks,documents:[m.documentA,m.concurrent0,m.concurrent1,m.concurrent2,m.documentB,m.preparedBeforeChange,m.documentD,...m.batch,m.reissued],historicalPdf:'unchanged',ui:'desktop/mobile OK',javascriptErrors:errors.length}));
  await emisor.dispose();await anon.dispose();
 }finally{await browser.close();}
})().catch(e=>{console.error(e.stack);process.exitCode=1;});
