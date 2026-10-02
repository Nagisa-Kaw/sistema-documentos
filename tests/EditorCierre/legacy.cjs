const h=require('../Produccion/helpers.cjs'),{chromium}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
(async()=>{let b;try{
 b=await chromium.launch({channel:'chrome',headless:true});const before=h.execFileSync('git',['show','2ed61f70c59051eaafe0133fb7303b6392bb0609:web/SistemaDocumentos.Web/wwwroot/js/documento-renderer.js'],{cwd:h.repo,encoding:'utf8'});
 const baseline=JSON.parse(h.fs.readFileSync(h.path.join(h.out,'baseline-sistema_documentos.json'))),designs=baseline.files.filter(x=>x.uri.endsWith('.json')).slice(0,3);
 for(const [index,file]of designs.entries()){
  const source=JSON.parse(h.fs.readFileSync(h.path.join(h.repo,'backend/SistemaDocumentos.Api/App_Data/recursos',file.uri)));
  for(const side of ['before','after']){
   const p=await b.newPage();for(const script of ['lib/fabric/fabric.min.js','lib/qrcode/qrcode.js','lib/jspdf/jspdf.umd.min.js'])await p.addScriptTag({path:h.path.join(h.repo,'web/SistemaDocumentos.Web/wwwroot',script)});
   if(side==='before')await p.addScriptTag({content:before});else{await p.addScriptTag({path:h.path.join(h.repo,'web/SistemaDocumentos.Web/wwwroot/js/documento-layout.js')});await p.addScriptTag({path:h.path.join(h.repo,'web/SistemaDocumentos.Web/wwwroot/js/documento-renderer.js')});}
   const data=await p.evaluate(design=>DocumentoRenderer.renderPdf({disenoResuelto:design,anchoPt:design.pageWidth,altoPt:design.pageHeight,folio:'QA-LEGACY',urlValidacion:'https://example.invalid/legacy'}),source);
   h.fs.writeFileSync(h.path.join(h.out,`legacy-${index}-${side}.pdf`),Buffer.from(data,'base64'));await p.close();
  }
 }
 h.save('legacy-result.json',{templates:designs.length,gridAbsent:true,autoFitOptIn:true});console.log('Tres diseños históricos renderizados antes/después sin editar sus JSON.');
 }finally{await b?.close();}})().catch(h.reportFailure);
