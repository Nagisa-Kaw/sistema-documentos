// Prueba de integración local. Crea únicamente muestras QA; evidencias fuera del repositorio.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const {execFileSync} = require('node:child_process');
const {chromium} = require(process.env.PLAYWRIGHT_MODULE_PATH || 'playwright');
const repo=path.resolve(__dirname,'../..'), out=path.resolve(process.argv[2]);
assert(!out.startsWith(repo+path.sep));fs.mkdirSync(out,{recursive:true});
const api='http://localhost:5139',web='http://localhost:5161',headers={'X-SistemaDocs-Request':'1'};
const secrets=Object.fromEntries(execFileSync('dotnet',['user-secrets','list','--project',path.join(repo,'backend/SistemaDocumentos.Api')],{encoding:'utf8'}).trim().split(/\r?\n/).map(s=>{const n=s.indexOf(' = ');return[s.slice(0,n),s.slice(n+3)];}));
const file=path.join(out,'manifest.json');const m=fs.existsSync(file)?JSON.parse(fs.readFileSync(file)):{};
const save=()=>fs.writeFileSync(file,JSON.stringify(m,null,2));
const sha=b=>crypto.createHash('sha256').update(b).digest('hex');
const credentials=role=>({email:secrets[`DevelopmentUsers:${role}:Email`],password:secrets[`DevelopmentUsers:${role}:Password`]});
async function call(client,route,method='GET',data,expected=200){const r=await client.fetch(api+route,{method,data,headers});if(r.status()!==expected)throw new Error(`${method} ${route}: ${r.status()} ${(await r.text()).slice(0,400)}`);return expected===204?null:r.json();}
(async()=>{
 const browser=await chromium.launch({channel:'chrome',headless:true});
 try{
 const context=await browser.newContext({viewport:{width:1440,height:1000}}),page=await context.newPage(),errors=[];
 page.on('pageerror',e=>errors.push(e.message));
 await page.goto(web+'/Cuenta/Login');await page.locator('#Email').fill(credentials('Admin').email);await page.locator('#Password').fill(credentials('Admin').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL(web+'/');
 const admin=context.request;
 const today=new Date().toISOString().slice(0,10),past='2026-01-01';
 for(const number of [1,2]){
  const data=await page.evaluate(n=>{const c=document.createElement('canvas');c.width=600;c.height=150;const g=c.getContext('2d');g.strokeStyle=n===1?'#173a72':'#145c39';g.lineWidth=3;g.beginPath();g.moveTo(28,85);g.bezierCurveTo(100,0,80,130,155,45);g.bezierCurveTo(185,10,190,105,300,48);g.bezierCurveTo(360,10,380,95,570,45);g.stroke();g.font='22px Arial';g.fillStyle=g.strokeStyle;g.fillText(`FIRMA QA ${n} · SIN VALIDEZ OFICIAL`,70,132);return c.toDataURL('image/png').split(',')[1];},number);
  fs.writeFileSync(path.join(out,`firma-qa-${number}.png`),Buffer.from(data,'base64'));
 }
 const stamp=await page.evaluate(()=>{const c=document.createElement('canvas');c.width=180;c.height=180;const g=c.getContext('2d');g.strokeStyle='#173a72';g.lineWidth=4;g.beginPath();g.arc(90,90,78,0,Math.PI*2);g.stroke();g.font='bold 20px Arial';g.fillStyle='#173a72';g.textAlign='center';g.fillText('SELLO QA',90,85);g.font='14px Arial';g.fillText('NO OFICIAL',90,110);return c.toDataURL('image/png').split(',')[1];});
 fs.writeFileSync(path.join(out,'sello-qa.png'),Buffer.from(stamp,'base64'));
 if(!m.signerA){
  await page.goto(web+'/Firmantes');await page.locator('#newSigner').click();await page.locator('#signerName').fill('Alejandro QA');await page.locator('#signerLastName').fill('Ramírez');await page.locator('#signerTitle').fill('Dr.');await page.locator('#signerInstitution').selectOption('1');await page.locator('#signerPosition').fill('Director de prueba');await page.locator('#signerStart').fill(past);
  const response=page.waitForResponse(r=>r.url()===api+'/api/firmantes'&&r.request().method()==='POST');await page.getByRole('button',{name:'Guardar nombramiento'}).click();const r=await response;assert.equal(r.status(),200);m.signerA=(await r.json()).id;save();
 }
 const upload=async(id,n,withSeal=false)=>{const multipart={archivo:{name:`firma-qa-${n}.png`,mimeType:'image/png',buffer:fs.readFileSync(path.join(out,`firma-qa-${n}.png`))}};if(withSeal)multipart.sello={name:'sello-qa.png',mimeType:'image/png',buffer:fs.readFileSync(path.join(out,'sello-qa.png'))};const r=await admin.post(api+`/api/firmantes/${id}/firmas`,{headers,multipart});assert.equal(r.status(),200,await r.text());return r.json();};
 if(!m.firmaA){
  await page.goto(web+'/Firmantes');await page.locator(`[data-view="${m.signerA}"]`).click();await page.locator('#signatureFile').setInputFiles(path.join(out,'firma-qa-1.png'));await page.locator('#sealFile').setInputFiles(path.join(out,'sello-qa.png'));
  const response=page.waitForResponse(r=>r.url().endsWith(`/api/firmantes/${m.signerA}/firmas`)&&r.request().method()==='POST');await page.getByRole('button',{name:'Guardar nueva firma'}).click();const r=await response;assert.equal(r.status(),200,await r.text());m.firmaA=(await r.json()).id;save();
 }
 await page.goto(web+'/Plantillas');await page.locator('summary').filter({hasText:'Firmante institucional'}).click();await page.locator('#addSignerMarker').click();await page.locator('#signerMarkerChoice').selectOption(String(m.firmaB||m.firmaA));await page.locator('#signerMarkerKey').fill('FIRMA_DIRECTOR');await page.locator('#signerShowSeal').check();await page.locator('#applySignerMarker').click();
 assert(await page.locator('#ungroupSelection').isDisabled());
 await page.locator('#duplicateSelection').click();await page.waitForTimeout(200);assert.notEqual(await page.locator('#signerMarkerKey').inputValue(),'FIRMA_DIRECTOR');await page.locator('#undoTemplate').click();await page.waitForTimeout(200);await page.locator('#redoTemplate').click();await page.waitForTimeout(200);await page.locator('.template-layer-select').first().click();await page.locator('#deleteSelection').click();
 await page.screenshot({path:path.join(out,'editor-firmante.png'),fullPage:true});
 const published=await call(admin,'/api/documentos/publicaciones');const source=published.find(x=>x.plantilla==='Constancia QR - prueba de ciclo');assert(source);
 const sourceVersion=await call(admin,`/api/plantillas/${source.plantillaId}/versiones/${source.version}`);
 const original=await call(admin,`/api/plantillas/${source.plantillaId}/versiones/${source.version}/diseno`);
 const design=firmaId=>{const d=structuredClone(original);d.canvas.objects.push({type:'Group',left:65,top:460,originX:'left',originY:'top',width:300,height:160,scaleX:1,scaleY:1,angle:0,objects:[{type:'Rect',left:0,top:0,originX:'center',originY:'center',width:300,height:160,fill:'#f8fafc',strokeWidth:0}],data:{kind:'firmante',modo:'fijo',marcador:'FIRMA_DIRECTOR',firmaId,mostrarFirma:true,mostrarNombre:true,mostrarCargo:true,mostrarInstitucion:false,mostrarSello:true,firmanteFontSize:13,firmanteColor:'#1f2937'}});return d;};
 if(!m.template){m.template=(await call(admin,'/api/plantillas','POST',{nombre:'Constancia con firmante - QA 2026-09-21',descripcion:'Prueba local de firma visual e historial; no oficial.'},201)).id;save();}
 const versionRequest=(numero,d)=>({numero,tipoDocumentoId:sourceVersion.tipoDocumentoId,institucionVersionId:sourceVersion.institucionVersionId,anchoPt:612,altoPt:792,notasCambio:'QA firmantes',diseno:d,variables:sourceVersion.variables.map(x=>({variableId:x.id,obligatoria:x.obligatoria}))});
 let versions=await call(admin,`/api/plantillas/${m.template}/versiones`);
 if(!versions.some(x=>x.numero===1))await call(admin,`/api/plantillas/${m.template}/versiones`,'POST',versionRequest(1,design(m.firmaA)),201);
 if(!m.pubA){m.pubA=(await call(admin,`/api/plantillas/${m.template}/versiones/1/publicar`,'POST',{},201)).id;save();}
 const emisor=await browser.newContext();await call(emisor.request,'/api/auth/login','POST',credentials('Emisor'));const renderPage=await emisor.newPage();await renderPage.goto(web+'/Documentos');await renderPage.waitForFunction(()=>!!window.DocumentoRenderer&&!!window.fabric?.StaticCanvas);
 async function emit(key,publication,name){
  if(!m[key]){const prepared=await call(emisor.request,'/api/documentos/preparar','POST',{publicacionPlantillaId:publication,valores:{NOMBRE:name}});const pdfBase64=await renderPage.evaluate(x=>window.DocumentoRenderer.renderPdf(x),prepared);const doc=await call(emisor.request,'/api/documentos/generar','POST',{preparacionId:prepared.preparacionId,pdfBase64},201);m[key]={id:doc.id,folio:doc.folio};save();}
  const r=await emisor.request.get(api+`/api/documentos/${m[key].id}/pdf`);assert.equal(r.status(),200);const bytes=await r.body();fs.writeFileSync(path.join(out,`${key}.pdf`),bytes);
  const signatures=await call(emisor.request,`/api/documentos/${m[key].id}/firmas`);assert.equal(signatures.length,1);return{hash:sha(bytes),signatures};
 }
 const a=await emit('documentA',m.pubA,'Beneficiario QA histórico A');
 if(!m.hashA){m.hashA=a.hash;m.signatureA=a.signatures;save();}else assert.equal(a.hash,m.hashA);
 console.log('Documento A y DocumentoFirma creados; huella histórica registrada.');
 if(!m.firmaA2){m.firmaA2=(await upload(m.signerA,2,true)).id;save();}
 // La publicación v1 conserva explícitamente firmaA aunque aparezca una nueva imagen.
 const oldBindings=await call(emisor.request,`/api/documentos/${m.documentA.id}/firmas`);assert.deepEqual(oldBindings,m.signatureA);
 if(!m.signerB){m.signerB=(await call(admin,`/api/firmantes/${m.signerA}/versiones`,'POST',{nombre:'Alejandro QA actualizado',apellidoPaterno:'Ramírez',tratamiento:'Dr.',institucionVersionId:1,cargo:'Director de prueba',inicio:today,fin:null})).id;save();}
 if(!m.firmaB){m.firmaB=(await upload(m.signerB,2,true)).id;save();}
 if(!m.replaced){await call(admin,`/api/firmantes/${m.signerA}/reemplazar`,'POST',{nuevoFirmanteId:m.signerB,fecha:today},204);m.replaced=true;save();}
 versions=await call(admin,`/api/plantillas/${m.template}/versiones`);
 if(!versions.some(x=>x.numero===2))await call(admin,`/api/plantillas/${m.template}/versiones`,'POST',versionRequest(2,design(m.firmaB)),201);
 if(!m.pubB){m.pubB=(await call(admin,`/api/plantillas/${m.template}/versiones/2/publicar`,'POST',{},201)).id;save();}
 const b=await emit('documentB',m.pubB,'Beneficiario QA posterior B');m.hashB=b.hash;assert.notEqual(b.hash,m.hashA);assert(b.signatures[0].nombre.includes('actualizado'));assert.equal(b.signatures[0].versionPersona,2);
 const again=await emisor.request.get(api+`/api/documentos/${m.documentA.id}/pdf`);m.hashAAfter=sha(await again.body());assert.equal(m.hashAAfter,m.hashA);assert.deepEqual(await call(emisor.request,`/api/documentos/${m.documentA.id}/firmas`),m.signatureA);save();
 console.log('Cambio de persona/firma y reemplazo comprobados. PDF A y su historial no cambiaron.');
 if(!m.lot){const r=await emisor.request.post(api+'/api/documentos/lotes/importaciones',{headers,multipart:{archivo:{name:'lote-5.xlsx',mimeType:'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',buffer:fs.readFileSync('C:/Users/Jorge/Documents/SistemaDocumentos/Verificaciones/2026-09-18-lotes/lote-5.xlsx')}}});assert.equal(r.status(),200);const imp=await r.json();const config={importacionId:imp.id,hoja:imp.hojas[0].nombre,publicacionPlantillaId:m.pubB,mapeo:{NOMBRE:0}};const preview=await call(emisor.request,'/api/documentos/lotes/preview','POST',config);assert.equal(preview.validas,5);m.lot=(await call(emisor.request,'/api/documentos/lotes','POST',{idempotencia:crypto.randomUUID(),configuracion:config,soloValidas:false})).id;save();}
 let lot=await call(emisor.request,'/api/documentos/lotes/'+m.lot);
 for(const row of lot.filas){if(row.documentoId)continue;const result=await call(emisor.request,`/api/documentos/lotes/${m.lot}/filas/${row.fila}/preparar`,'POST',{});const pdfBase64=await renderPage.evaluate(x=>window.DocumentoRenderer.renderPdf(x),result.preparado);await call(emisor.request,`/api/documentos/lotes/${m.lot}/filas/${row.fila}/confirmar`,'POST',{preparacionId:result.preparado.preparacionId,pdfBase64});}
 lot=await call(emisor.request,'/api/documentos/lotes/'+m.lot);assert.equal(lot.exitosas,5);m.batch=lot.filas.map(x=>({id:x.documentoId,folio:x.folio}));save();
 for(const row of m.batch){const signatures=await call(emisor.request,`/api/documentos/${row.id}/firmas`);assert.equal(signatures.length,1);assert.deepEqual({...signatures[0],aplicadoEn:null},{...b.signatures[0],aplicadoEn:null});const pdf=await emisor.request.get(api+`/api/documentos/${row.id}/pdf`);assert.equal(pdf.status(),200);fs.writeFileSync(path.join(out,`${row.folio}.pdf`),await pdf.body());}
 const zip=await emisor.request.get(api+`/api/documentos/lotes/${m.lot}/pdfs.zip`);assert.equal(zip.status(),200);fs.writeFileSync(path.join(out,'lote-firmantes.zip'),await zip.body());
 const anon=await browser.newContext();
 for(const doc of [m.documentA,m.documentB,...m.batch]){const record=await call(emisor.request,'/api/documentos/'+doc.id);const validation=await call(anon.request,'/api/validacion/codigos/'+record.codigoValidacion);assert(validation.esValido);assert.equal(validation.folio,doc.folio);assert(!('firmas' in validation));}
 await anon.close();
 await page.goto(web+'/Firmantes');
 // El listado aparece antes de terminar de descargar las miniaturas protegidas.
 // Esperar el fin de la carga evita que run() ignore un clic mientras está ocupado.
 await page.locator('#firmantesApp:not([aria-busy="true"])').waitFor();
 await page.locator(`[data-view="${m.signerB}"]`).click();await page.locator('#signerHistory table').waitFor();await page.screenshot({path:path.join(out,'firmantes-historial.png'),fullPage:true});
 await page.setViewportSize({width:390,height:844});await page.waitForTimeout(350);assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));await page.screenshot({path:path.join(out,'firmantes-mobile.png'),fullPage:true});
 assert.deepEqual(errors,[]);await emisor.close();
 console.log(JSON.stringify({documentA:m.documentA,documentB:m.documentB,hashA:m.hashA,hashAAfter:m.hashAAfter,batch:lot.exitosas,history:'OK',publicValidation:'OK'}));
 }finally{await browser.close();}
})().catch(e=>{console.error(e.message);process.exitCode=1;});
