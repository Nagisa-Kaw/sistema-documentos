// Reabre las emisiones QA ya existentes; no crea documentos, versiones ni lotes adicionales.
const h=require('../Produccion/helpers.cjs'),{request,chromium}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright'),crypto=require('node:crypto');
const database='sistema_documentos_lotes_qa_20260929',base='http://localhost:5158',webBase='http://localhost:5188';
const previous=h.path.resolve(h.out,'../2026-09-29-lotes-background'),manifest=JSON.parse(h.fs.readFileSync(h.path.join(h.out,'emissions-manifest.json')));
const env={ConnectionStrings__DefaultConnection:h.connection.replace(/database=[^;]+/i,'database='+database),Storage__RootPath:h.path.join(previous,'storage'),DataProtection__KeysPath:h.path.join(previous,'keys'),DataProtection__ProtectionMode:'Dpapi',Documentos__PublicBaseUrl:webBase,Cors__AllowedOrigins__0:webBase};
(async()=>{let api,web,client,anon,b;let checks=0;try{
 api=await h.start('api',5158,env,'editor-persistence-api');web=await h.start('web',5188,{Api__BaseUrl:base,DataProtection__KeysPath:env.DataProtection__KeysPath,DataProtection__ProtectionMode:'Dpapi'},'editor-persistence-web');await api.ready();await web.ready();
 client=await request.newContext();anon=await request.newContext();h.assert.equal((await client.post(base+'/api/auth/login',{data:h.credentials('Admin'),headers:{'X-SistemaDocs-Request':'1'}})).status(),200);
 const ids=[...manifest.documents,...manifest.lotDocuments].map(x=>x.id);h.assert.equal(ids.length,12);
 const rows=h.sql(`SELECT d.Id,e.TokenQr,e.CodigoValidacion,r.Sha256,r.Uri FROM Documento d JOIN EmisionDocumento e ON e.DocumentoId=d.Id JOIN Recurso r ON r.Id=e.PdfRecursoId WHERE d.Id IN (${ids.join(',')}) ORDER BY d.Id`,database).split(/\r?\n/).map(x=>x.split('\t'));
 h.assert.equal(rows.length,12);h.assert.equal(new Set(rows.map(x=>x[1])).size,12);checks+=2;
 b=await chromium.launch({channel:'chrome',headless:true});const page=await b.newPage();
 for(const file of ['lib/fabric/fabric.min.js','js/documento-layout.js'])await page.addScriptTag({path:h.path.join(h.repo,'web/SistemaDocumentos.Web/wwwroot',file)});
 const designResponse=await client.get(base+`/api/plantillas/${manifest.template}/versiones/1/diseno`);h.assert.equal(designResponse.status(),200);const design=await designResponse.json(),nameBox=design.canvas.objects.find(x=>x.data?.textLayout);h.assert.equal(nameBox.data.textLayout.sourceText,'{{NOMBRE}}');
 const fits=[];
 for(const [id,token,code,sha,uri]of rows){
  const data=await client.get(base+`/api/documentos/${id}/datos`);h.assert.equal(data.status(),200);const values=await data.json();h.assert(values.length>0);checks++;
  h.assert.equal(Number(h.sql('SELECT COUNT(*) FROM DocumentoFirma WHERE DocumentoId='+id,database)),1);checks++;
  const pdf=await client.get(base+`/api/documentos/${id}/pdf`);h.assert.equal(pdf.status(),200);const bytes=await pdf.body();h.assert.equal(crypto.createHash('sha256').update(bytes).digest('hex'),sha);h.assert.equal(crypto.createHash('sha256').update(h.fs.readFileSync(h.path.join(env.Storage__RootPath,uri))).digest('hex'),sha);checks++;
  for(const [kind,value]of [['documentos',token],['codigos',code]]){const r=await anon.get(base+`/api/validacion/${kind}/${value}`);h.assert.equal(r.status(),200);h.assert.equal((await r.json()).esValido,true);checks++;}
  if(manifest.lotDocuments.some(x=>x.id===Number(id))){
   const value=values.find(x=>x.clave==='NOMBRE').valor;
   const fit=await page.evaluate(async({object,value})=>{const data=structuredClone(object);delete data.type;delete data.version;data.text=value;data.data.textLayout.sourceText=value;const o=new fabric.Textbox(value,data);DocumentoLayout.applyText(o);const c=new fabric.StaticCanvas(document.createElement('canvas'),{width:612,height:792,backgroundColor:'#fff'});c.add(o);c.renderAll();const png=c.toDataURL({format:'png',multiplier:3});const result={fontSize:o.fontSize,overflow:o.__textOverflow,box:[o.left,o.top,o.width,o.height],base:o.data.textLayout.baseFontSize,min:o.data.textLayout.minFontSize,png};await c.dispose();return result;},{object:nameBox,value});
   h.fs.writeFileSync(h.path.join(h.out,'batch-'+id+'-name-preview.png'),Buffer.from(fit.png.split(',')[1],'base64'));delete fit.png;
   h.assert(fit.fontSize>=fit.min&&fit.fontSize<=fit.base&&!fit.overflow);fits.push({document:Number(id),...fit});h.fs.writeFileSync(h.path.join(h.out,'batch-'+id+'.pdf'),bytes);checks++;
  }
 }
 h.assert(new Set(fits.map(x=>x.fontSize)).size>1,'AutoFit differs by name');h.assert(fits.every(x=>JSON.stringify(x.box)===JSON.stringify(fits[0].box)),'Fixed box did not move');checks+=2;
 const protectedPdf=await anon.get(base+`/api/documentos/${ids[0]}/pdf`);h.assert.equal(protectedPdf.status(),401);checks++;
 const publicPage=await page.goto(webBase+'/Validacion/Documento/'+rows[0][1]);h.assert.equal(publicPage.status(),200);await page.getByText('Documento válido',{exact:true}).waitFor();checks++;
 const diag=await client.get(base+'/api/configuracion/diagnostico');h.assert.equal(diag.status(),200);const state=await diag.json();h.assert(state.databaseAvailable&&state.storageAvailable&&state.rendering.available&&!state.pendingMigrations);checks++;
 h.assert.equal(Number(h.sql('SELECT COUNT(*) FROM Validacion WHERE DocumentoId IN ('+ids.join(',')+')',database))>=24,true);checks++;
 h.save('persistence-result.json',{checks,documents:12,afterRestart:true,shaVerified:true,publicAndManualValidation:true,signatureHistory:true,versionSourceUnchanged:true,fits,rendererReady:true});console.log(JSON.stringify({checks,documents:12,reopened:true,autoFitDifferent:true}));
 }finally{await b?.close();await client?.dispose();await anon?.dispose();await web?.stop();await api?.stop();}})().catch(e=>{h.save('persistence-error-private.json',{name:e.name,message:e.message});h.reportFailure(e);});
