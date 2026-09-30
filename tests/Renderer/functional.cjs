// QA representativa y acotada. Manifiesto externo evita emitir de nuevo al repetir.
const {fs,path,assert,repo,out,sql,credentials,save,start,pause}=require('../Produccion/helpers.cjs');
const {chromium,request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const crypto=require('node:crypto'),apiUrl='http://localhost:5139',webUrl='http://localhost:5161',headers={'X-SistemaDocs-Request':'1'};
const fidelityOnly=process.argv.includes('--fidelity-corrected'),manifestName=fidelityOnly?'fidelity-manifest.json':'functional-manifest.json';
const file=path.join(out,manifestName),m=fs.existsSync(file)?JSON.parse(fs.readFileSync(file)):{};
const persist=()=>save(manifestName,m);
const values={NOMBRE:'QA fidelidad servidor',CURSO:'Render documental',FECHA:'2026-09-29'};
(async()=>{
 let api=await start('api',5139,{},'functional-api'),web=await start('web',5161,{},'functional-web'),browser;
 let checks=0;const ok=(v,label)=>{assert(v,label);checks++;};
 try{
  await api.ready();await web.ready();browser=await chromium.launch({channel:'chrome',headless:true});
  const context=await browser.newContext({viewport:{width:1440,height:1000}}),page=await context.newPage(),errors=[];page.on('pageerror',e=>errors.push(e.message));
  await page.goto(webUrl+'/Cuenta/Login');await page.locator('#Email').fill(credentials('Admin').email);await page.locator('#Password').fill(credentials('Admin').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL(webUrl+'/');
  const admin=context.request,anon=await request.newContext();
  async function call(route,data,expected=200){const r=await admin.fetch(apiUrl+route,{method:data===undefined?'GET':'POST',data,headers});if(r.status()!==expected){console.error('HTTP inesperado '+r.status()+' en '+route.split('/').slice(0,4).join('/'));save('functional-error.json',await r.json());}assert.equal(r.status(),expected);checks++;return r.json();}
  const source=(await call('/api/documentos/publicaciones')).find(x=>x.id===9);ok(source,'source publication');
  const version=await call(`/api/plantillas/${source.plantillaId}/versiones/${source.version}`),original=await call(`/api/plantillas/${source.plantillaId}/versiones/${source.version}/diseno`);
  const catalog=await call('/api/catalogos/variables'),variables=[...new Map([...version.variables.map(x=>({variableId:x.id,obligatoria:x.obligatoria})),...catalog.filter(x=>['CURSO','FECHA'].includes(x.clave)).map(x=>({variableId:x.id,obligatoria:false,valorPredeterminado:x.clave==='CURSO'?values.CURSO:values.FECHA}))].map(x=>[x.variableId,x])).values()];
  if(!m.template){m.template=(await call('/api/plantillas',{nombre:'QA render servidor - fidelidad '+(fidelityOnly?'corregida ':'')+'2026-09-29',descripcion:'Muestra técnica local. No documento institucional definitivo.'},201)).id;persist();}
  m.publications??=[];m.documents??=[];
  await page.goto(webUrl+'/Documentos');await page.waitForFunction(()=>!!window.DocumentoRenderer);
  const formats=[['carta-vertical',612,792],['carta-horizontal',792,612],['a4-vertical',595.28,841.89],['a4-horizontal',841.89,595.28]];
  for(let i=0;i<formats.length;i++){
   const [format,width,height]=formats[i],name=(fidelityOnly?'fidelity-v2-':'')+format;
   if(!m.publications[i]){
    const design=await page.evaluate(async({original,width,height})=>{
     const f=window.fabric;f.FabricObject.customProperties=['id','data','isBackground'];
     // Fabric 7 usa origen central por defecto: esta fixture usa coordenadas de esquina.
     f.FabricObject.ownDefaults.originX='left';f.FabricObject.ownDefaults.originY='top';
     const canvas=new f.StaticCanvas(document.createElement('canvas'),{width,height});
     const t=(text,left,top,size=16,extra={})=>new f.Textbox(text,{left,top,width:width-80,fontFamily:'Arial',fontSize:size,fill:'#183653',...extra});
     canvas.add(new f.Rect({left:0,top:0,width,height,fill:'#ffffff',strokeWidth:0,isBackground:true}));
     const header=new f.Group([t('{{INSTITUCION}}',0,0,14),new f.Line([0,28,width-80,28],{stroke:'#2452a6',strokeWidth:2})],{left:40,top:22,data:{kind:'header'}});canvas.add(header);
     canvas.add(t('{{TIPO_DOCUMENTO}}',40,70,25,{fontFamily:'Times New Roman',fontWeight:'bold'}),t('Beneficiario: {{NOMBRE}}',40,115,18),t('Folio: {{FOLIO}} · Nº {{NUMERO_DOCUMENTO}}',40,148,11),t('Curso: {{CURSO}} · Fecha: {{FECHA}}',40,175,14));
     canvas.add(t('Texto rotado y escalado',50,height*.39,15,{angle:-7,scaleX:1.1,scaleY:1.1,width:250}));
     canvas.add(new f.Rect({left:width-160,top:height*.34,width:90,height:50,fill:'#dbeafe',stroke:'#2452a6',strokeWidth:2,angle:12}),new f.Circle({left:width-120,top:height*.48,radius:22,fill:'rgba(36,82,166,0.25)',stroke:'#2452a6',strokeWidth:2}));
     const logo=document.createElement('canvas');logo.width=240;logo.height=80;const l=logo.getContext('2d');l.fillStyle='#2452a6';l.fillRect(0,0,80,80);l.fillStyle='white';l.font='bold 26px Arial';l.fillText('QA',20,50);l.fillStyle='#2452a6';l.fillText('LOGO',95,50);
     const image=await f.FabricImage.fromURL(logo.toDataURL());image.set({left:width-185,top:height*.23,scaleX:.6,scaleY:.6,data:{kind:'image',name:'Logo QA'}});canvas.add(image);
     const cells=['Curso','Fecha','{{CURSO}}','{{FECHA}}'],children=[];
     for(let r=0;r<2;r++)for(let c=0;c<2;c++){children.push(new f.Rect({left:c*150,top:r*30,width:150,height:30,fill:r?'#fff':'#e8eefb',stroke:'#91a4bb',strokeWidth:1}));children.push(new f.Textbox(cells[r*2+c],{left:c*150+6,top:r*30+7,width:138,fontFamily:'Arial',fontSize:11,fill:'#183653'}));}
     canvas.add(new f.Group(children,{left:40,top:height*.48,data:{kind:'table',rows:2,columns:2,cells}}));
     const marker=original.canvas.objects.find(o=>o.data?.kind==='firmante');if(marker){const group=await f.Group.fromObject(marker);group.set({originX:'left',originY:'top',left:40,top:height*.65,scaleX:.85,scaleY:.85});canvas.add(group);}
     const qr=original.canvas.objects.find(o=>o.data?.kind==='qr');if(qr){const image=await f.FabricImage.fromObject(qr);image.set({originX:'left',originY:'top',left:width-170,top:height-210,scaleX:128/image.width,scaleY:128/image.height});canvas.add(image);}
     const footer=new f.Group([new f.Line([0,0,width-80,0],{stroke:'#2452a6',strokeWidth:1}),t('QA · {{SIGLAS_INSTITUCION}} · {{FOLIO}}',0,10,11)],{left:40,top:height-55,data:{kind:'footer'}});canvas.add(footer);
     const design={schemaVersion:3,pageFormat:Math.abs(width-height)===180?'carta':'a4',pageOrientation:width>height?'landscape':'portrait',pageWidth:width,pageHeight:height,canvas:canvas.toJSON()};await canvas.dispose();return design;
    },{original,width,height});
    save(name+'-design.json',design);
    const versions=await call(`/api/plantillas/${m.template}/versiones`);
    if(!versions.some(x=>x.numero===i+1))await call(`/api/plantillas/${m.template}/versiones`,{numero:i+1,tipoDocumentoId:version.tipoDocumentoId,institucionVersionId:version.institucionVersionId,anchoPt:width,altoPt:height,notasCambio:'QA fidelidad '+name,diseno:design,variables},201);
    m.publications[i]=(await call(`/api/plantillas/${m.template}/versiones/${i+1}/publicar`,{},201)).id;persist();
   }
   if(!m.documents[i]){
    let prepared,doc;
    if(i===0){
     await page.reload();await page.locator(`#publicationSelect option[value="${m.publications[i]}"]`).waitFor({state:'attached'});await page.locator('#openDocumentModal').click();await page.locator('#publicationSelect').selectOption(String(m.publications[i]));
     for(const field of await page.locator('[data-variable-key]').all()){const key=await field.getAttribute('data-variable-key');if(values[key])await field.fill(values[key]);}
     await page.evaluate(()=>{window.qaPreviewRenderer=window.DocumentoRenderer;window.DocumentoRenderer={renderPdf:()=>{throw Error('El cliente no debe renderizar el PDF oficial');}};});
     const pre=page.waitForResponse(r=>r.url()===apiUrl+'/api/documentos/preparar'&&r.request().method()==='POST'),generated=page.waitForResponse(r=>r.url()===apiUrl+'/api/documentos/generar'&&r.request().method()==='POST');
     await page.locator('#newDocumentForm button[type="submit"]').click();prepared=await (await pre).json();const response=await generated;ok(response.status()===201,'Web server emission');ok(Object.keys(response.request().postDataJSON()).join(',')==='preparacionId','browser sends no bytes');doc=await response.json();await page.evaluate(()=>window.DocumentoRenderer=window.qaPreviewRenderer);
    }else{prepared=await call('/api/documentos/preparar',{publicacionPlantillaId:m.publications[i],valores:values});doc=await call('/api/documentos/generar',{preparacionId:prepared.preparacionId},201);}
    m.documents[i]={id:doc.id,folio:doc.folio,name,width,height,prepared};persist();
   }
   const d=m.documents[i],pdf=await admin.get(apiUrl+`/api/documentos/${d.id}/pdf`);ok(pdf.status()===200,'official PDF');fs.writeFileSync(path.join(out,name+'-server.pdf'),await pdf.body());fs.writeFileSync(path.join(out,name+'-client.pdf'),Buffer.from(await page.evaluate(p=>DocumentoRenderer.renderPdf(p),d.prepared),'base64'));
   const current=await call(`/api/documentos/${d.id}`),publicResult=await (await anon.get(apiUrl+'/api/validacion/codigos/'+d.prepared.codigoValidacion)).json();
   ok(publicResult.folio===d.folio&&publicResult.esValido===(current.estado==='Vigente'),'public manual preserves lifecycle state');
  }
  console.log('Carta/A4 y Web oficial: OK');
  if(fidelityOnly){save('fidelity-result.json',{checks,formats:4,javascriptErrors:errors});return;}
  if(!m.lot){const r=await admin.post(apiUrl+'/api/documentos/lotes/importaciones',{headers,multipart:{archivo:{name:'lote-5.xlsx',mimeType:'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',buffer:fs.readFileSync(path.join(out,'../2026-09-18-lotes/lote-5.xlsx'))}}});ok(r.status()===200,'xlsx');const imp=await r.json();const config={importacionId:imp.id,hoja:imp.hojas[0].nombre,publicacionPlantillaId:m.publications[0],mapeo:{NOMBRE:0,FECHA:1}};ok((await call('/api/documentos/lotes/preview',config)).validas===5,'five preview rows');m.lot=(await call('/api/documentos/lotes',{idempotencia:crypto.randomUUID(),configuracion:config,soloValidas:false},200)).id;persist();}
  const lot=await call('/api/documentos/lotes/'+m.lot);for(const row of lot.filas){if(row.documentoId)continue;const p=await call(`/api/documentos/lotes/${m.lot}/filas/${row.fila}/preparar`,{});await call(`/api/documentos/lotes/${m.lot}/filas/${row.fila}/confirmar`,{preparacionId:p.preparado.preparacionId});}
  m.lotResult=await call('/api/documentos/lotes/'+m.lot);ok(m.lotResult.exitosas===5,'five official documents');const zip=await admin.get(apiUrl+`/api/documentos/lotes/${m.lot}/pdfs.zip`);ok(zip.status()===200,'ZIP');fs.writeFileSync(path.join(out,'lote-server-5.zip'),await zip.body());persist();console.log('Excel cinco filas y ZIP: OK');
  if(!m.concurrent){m.concurrent=[];const prepared=await Promise.all(Array.from({length:10},(_,i)=>call('/api/documentos/preparar',{publicacionPlantillaId:m.publications[0],valores:{...values,NOMBRE:'QA concurrente '+(i+1)}})));m.concurrentPrepared=prepared;persist();}
  if(m.concurrent.length<10){const pending=m.concurrentPrepared.filter(p=>!m.concurrent.some(d=>d.preparacionId===p.preparacionId));await Promise.all(pending.map(async p=>{const doc=await call('/api/documentos/generar',{preparacionId:p.preparacionId},201);m.concurrent.push({id:doc.id,folio:doc.folio,preparacionId:p.preparacionId});persist();}));}
  ok(new Set(m.concurrent.map(x=>x.folio)).size===10,'distinct concurrent folios');ok(Number(sql('SELECT COUNT(DISTINCT TokenQr) FROM EmisionDocumento WHERE DocumentoId IN ('+m.concurrent.map(x=>Number(x.id)).join(',')+')'))===10,'distinct QR');
  const diag=await call('/api/configuracion/diagnostico');ok(diag.rendering.peakConcurrency<=diag.rendering.maxConcurrency,'concurrency bounded');m.metrics=diag.rendering;persist();console.log('Concurrencia diez emisiones: OK');
  if(!m.reissued){m.reissueKey??=crypto.randomUUID();persist();const p=await call(`/api/documentos/${m.documents[1].id}/reemision/preparar`,{idempotencia:m.reissueKey,publicacionPlantillaId:m.publications[1],valores:{...values,NOMBRE:'QA reemisión oficial'},motivo:'ErrorDatos',confirmado:true});const body={idempotencia:p.idempotencia,preparacionId:p.preparado.preparacionId};const results=await Promise.all([1,2].map(()=>call(`/api/documentos/${m.documents[1].id}/reemision/confirmar`,body,201)));ok(results[0].id===results[1].id,'reissue replay');m.reissued={id:results[0].id,folio:results[0].folio};persist();}
  // Dos sustituciones preparadas y persistidas para fallos/reinicio/reintento posteriores.
  m.faults??=[];for(const [i,sourceIndex] of [[0,0],[1,2]])if(!m.faults[i]){const operation=crypto.randomUUID(),source=m.documents[sourceIndex];const p=await call(`/api/documentos/${source.id}/reemision/preparar`,{idempotencia:operation,publicacionPlantillaId:m.publications[sourceIndex],valores:{...values,NOMBRE:'QA sustitución recuperable '+i},cancelarOriginal:true,motivo:'Sustitucion',confirmado:true});m.faults[i]={source:source.id,operation,preparation:p.preparado.preparacionId};persist();}
  ok(errors.length===0,'JS');save('functional-result.json',{checks,formats:formats.map(x=>x[0]),webSendsOnlyPreparation:true,clientRendererNotCalled:true,excelDocuments:5,concurrentDocuments:10,reissueReplay:true,metrics:m.metrics,javascriptErrors:errors});
  console.log(JSON.stringify({checks,formats:4,excel:5,concurrency:10,web:'server only',javascriptErrors:errors.length}));
 }finally{if(browser)await browser.close();await api.stop();await web.stop();}
})().catch(require('../Produccion/helpers.cjs').reportFailure);
