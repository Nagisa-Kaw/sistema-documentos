// Exclusivamente DB/storage QA anteriores; manifiesto externo e idempotencia evitan repetir emisiones.
const h=require('../Produccion/helpers.cjs'),{chromium,request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright'),crypto=require('node:crypto');
const database='sistema_documentos_lotes_qa_20260929',apiUrl='http://localhost:5158',webUrl='http://localhost:5188',headers={'X-SistemaDocs-Request':'1'};
const previous=h.path.resolve(h.out,'../2026-09-29-lotes-background'),file=h.path.join(h.out,'emissions-manifest.json');
const m=h.fs.existsSync(file)?JSON.parse(h.fs.readFileSync(file)):{};const persist=()=>h.save('emissions-manifest.json',m);
const env={ConnectionStrings__DefaultConnection:h.connection.replace(/database=[^;]+/i,'database='+database),Storage__RootPath:h.path.join(previous,'storage'),DataProtection__KeysPath:h.path.join(previous,'keys'),DataProtection__ProtectionMode:'Dpapi',Documentos__PublicBaseUrl:webUrl,Cors__AllowedOrigins__0:webUrl};
(async()=>{let api,web,b;const clients=[];try{
 api=await h.start('api',5158,env,'editor-qa-api');web=await h.start('web',5188,{Api__BaseUrl:apiUrl,DataProtection__KeysPath:env.DataProtection__KeysPath,DataProtection__ProtectionMode:'Dpapi'},'editor-qa-web');await api.ready();await web.ready();
 b=await chromium.launch({channel:'chrome',headless:true});const ctx=await b.newContext({viewport:{width:1440,height:1000}}),page=await ctx.newPage();
 let logged=false;for(let attempt=0;attempt<3&&!logged;attempt++){
  await page.goto(webUrl+'/Cuenta/Login');await page.locator('#Email').fill(h.credentials('Admin').email);await page.locator('#Password').fill(h.credentials('Admin').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();
  try{await page.waitForURL(webUrl+'/',{timeout:8000});logged=true;}catch{await h.pause(1500);}
 }h.assert(logged,'QA login unavailable');
 let checks=0;const ok=(v,label)=>{if(!v)console.error('Fallo: '+label);h.assert(v,label);checks++;};
 const call=async(route,data,expected=200,client=ctx.request)=>{const r=await client.fetch(apiUrl+route,{method:data===undefined?'GET':'POST',data,headers});if(r.status()!==expected){console.error('HTTP '+r.status()+' en '+route.split('/').slice(0,4).join('/'));h.save('emission-error-private.json',await r.json());}ok(r.status()===expected,'HTTP');return r.json();};
 const source=(await call('/api/documentos/publicaciones')).find(x=>x.id===1);
 const version=await call(`/api/plantillas/${source.plantillaId}/versiones/${source.version}`),original=await call(`/api/plantillas/${source.plantillaId}/versiones/${source.version}/diseno`);
 if(!m.template){m.template=(await call('/api/plantillas',{nombre:'QA cierre editor 2026-10-02',descripcion:'QA aislada, no plantilla institucional definitiva.'},201)).id;persist();}
 const formats=JSON.parse(h.fs.readFileSync(h.path.join(h.out,'qa-designs.json')));m.publications??=[];m.documents??=[];
 const names=['ANA LÓPEZ','MARÍA FERNANDA GARCÍA LÓPEZ','JOSÉ ANTONIO DE LA PEÑA MUÑOZ HERNÁNDEZ RODRÍGUEZ','ÑANDÚ ÁLVAREZ','Ana María de los Ángeles Martínez del Río López'];
 for(let i=0;i<formats.length;i++){
  const item=formats[i],design=structuredClone(item.design),w=design.pageWidth,hg=design.pageHeight;
  const nameBox=design.canvas.objects.find(o=>o.data?.textLayout);nameBox.text='{{NOMBRE}}';nameBox.data.textLayout.sourceText='{{NOMBRE}}';
  for(const kind of ['qr','firmante']){const o=structuredClone(original.canvas.objects.find(o=>o.data?.kind===kind));o.left=kind==='qr'?w-170:60;o.top=hg-180;design.canvas.objects.push(o);}
  if(!m.publications[i]){
   await call(`/api/plantillas/${m.template}/versiones`,{numero:i+1,tipoDocumentoId:version.tipoDocumentoId,institucionVersionId:version.institucionVersionId,anchoPt:w,altoPt:hg,diseno:design,variables:version.variables.map(v=>({variableId:v.id,obligatoria:v.obligatoria})),notasCambio:'QA papel y nombre '+item.name},201);
   const loaded=await call(`/api/plantillas/${m.template}/versiones/${i+1}/diseno`);ok(JSON.stringify(loaded.canvas.objects)===JSON.stringify(design.canvas.objects),'API JSON exact');
   m.publications[i]=(await call(`/api/plantillas/${m.template}/versiones/${i+1}/publicar`,{},201)).id;persist();
   const locked=await ctx.request.put(apiUrl+`/api/plantillas/${m.template}/versiones/${i+1}/diseno`,{data:{diseno:design},headers});ok(locked.status()===409,'Publication immutable');
  }
  if(!m.documents[i]){
   const values={NOMBRE:names[i%names.length],CURSO:'Editor QA',FECHA:'2026-10-02',HORAS:'8',APROBADO:'true'};
   let doc;
   if(i===0){await page.goto(webUrl+'/Documentos');await page.locator(`#publicationSelect option[value="${m.publications[0]}"]`).waitFor({state:'attached'});await page.locator('#openDocumentModal').click();await page.locator('#publicationSelect').selectOption(String(m.publications[0]));
    for(const field of await page.locator('[data-variable-key]').all()){const key=await field.getAttribute('data-variable-key');if(values[key]){if(await field.getAttribute('type')==='checkbox')await field.setChecked(values[key]==='true');else if((await field.evaluate(e=>e.tagName))==='SELECT')await field.selectOption(values[key]);else await field.fill(values[key]);}}
    await page.evaluate(()=>{window.qaPreview=window.DocumentoRenderer;window.DocumentoRenderer={renderPdf:()=>{throw Error('Browser cannot create official PDF');}};});
    const preparation=page.waitForResponse(r=>r.url()===apiUrl+'/api/documentos/preparar'&&r.request().method()==='POST');
    const response=page.waitForResponse(r=>r.url()===apiUrl+'/api/documentos/generar'&&r.request().method()==='POST');await page.locator('#generateDocumentButton').click();const prepared=await (await preparation).json();const r=await response;if(r.status()!==201){console.error('Emisión Web HTTP '+r.status());h.save('web-emission-error-private.json',await r.json());h.save('failed-preparation-private.json',prepared);const bytes=await page.evaluate(p=>qaPreview.renderPdf(p),prepared);h.fs.writeFileSync(h.path.join(h.out,'failed-preview-private.pdf'),Buffer.from(bytes,'base64'));}ok(r.status()===201,'Web emission');ok(Object.keys(r.request().postDataJSON()).join(',')==='preparacionId','Browser sends preparation only');doc=await r.json();
   }else{const p=await call('/api/documentos/preparar',{publicacionPlantillaId:m.publications[i],valores:values});doc=await call('/api/documentos/generar',{preparacionId:p.preparacionId},201);}
   m.documents[i]={id:doc.id,folio:doc.folio,name:item.name};persist();
  }
  const r=await ctx.request.get(apiUrl+`/api/documentos/${m.documents[i].id}/pdf`);ok(r.status()===200,'Official PDF');h.fs.writeFileSync(h.path.join(h.out,item.name+'-emission.pdf'),await r.body());
 }
 if(!m.lot){const imp=await ctx.request.post(apiUrl+'/api/documentos/lotes/importaciones',{headers,multipart:{archivo:{name:'editor-nombres-5.xlsx',mimeType:'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',buffer:h.fs.readFileSync(h.path.join(h.out,'editor-nombres-5.xlsx'))}}});ok(imp.status()===200,'XLSX');const imported=await imp.json();
  const config={importacionId:imported.id,hoja:imported.hojas[0].nombre,publicacionPlantillaId:m.publications[0],mapeo:{NOMBRE:0,CURSO:1,FECHA:2,HORAS:3,APROBADO:4}};const preview=await call('/api/documentos/lotes/preview',config);ok(preview.validas===5,'Five valid rows');m.lot=(await call('/api/documentos/lotes',{idempotencia:crypto.randomUUID(),configuracion:config,soloValidas:false})).id;persist();}
 const lot=await require('../LotesBackground/client.cjs').completeLot(ctx.request,apiUrl,m.lot,headers);ok(lot.exitosas===5,'Five background official PDFs');m.lotDocuments=lot.filas.map(x=>({id:x.documentoId,folio:x.folio}));persist();
 const zip=await ctx.request.get(apiUrl+`/api/documentos/lotes/${m.lot}/pdfs.zip`);ok(zip.status()===200,'ZIP');h.fs.writeFileSync(h.path.join(h.out,'editor-5.zip'),await zip.body());
 for(const role of ['Anonimo','Consulta','Disenador','Emisor']){const client=await request.newContext();clients.push(client);if(role!=='Anonimo')await call('/api/auth/login',h.credentials(role),200,client);const r=await client.post(apiUrl+'/api/documentos/preparar',{headers,data:{publicacionPlantillaId:m.publications[0],valores:{NOMBRE:'Permisos QA',CURSO:'QA',FECHA:'2026-10-02',HORAS:'8',APROBADO:'true'}}});ok(r.status()===(role==='Anonimo'?401:role==='Emisor'?200:403),'Generation role '+role);}
 for(const kind of ['png','jpg']){const r=await ctx.request.get(apiUrl+`/api/documentos/${m.documents[0].id}/${kind}`);ok(r.status()===200,'Export '+kind);h.fs.writeFileSync(h.path.join(h.out,'sample-export.'+kind),await r.body());}
 for(const kind of ['pdf-combinado','reporte-excel','folios']){const r=await ctx.request.get(apiUrl+`/api/documentos/lotes/${m.lot}/${kind}`,{timeout:180000});ok(r.status()===200,'Export '+kind);}
 h.save('emissions-result.json',{database,isolatedStorage:true,checks,individualViaWeb:true,paperDocuments:7,backgroundDocuments:5,officialClientPdf:false,zip:true});console.log(JSON.stringify({checks,documents:7,batch:5,database}));
 }finally{for(const c of clients)await c.dispose();await b?.close();await web?.stop();await api?.stop();}})().catch(h.reportFailure);
