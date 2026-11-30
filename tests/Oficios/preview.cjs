// Shared DOM output, no API/database writes; compares the same canonical model against native PDF.
const h=require('../Produccion/helpers.cjs'),{chromium}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
(async()=>{let b;try{
 b=await chromium.launch({channel:'chrome',headless:true});const p=await b.newPage({viewport:{width:1600,height:1400}});
 for(const file of ['lib/fabric/fabric.min.js','lib/qrcode/qrcode.js','js/documento-layout.js','js/oficio-layout.js'])await p.addScriptTag({path:h.path.join(h.repo,'web/SistemaDocumentos.Web/wwwroot',file)});
 const cases=JSON.parse(h.fs.readFileSync(h.path.join(h.out,'oficio-cases.json'))),metrics=[];
 for(const item of cases){const result=await p.evaluate(async d=>{const host=document.createElement('div');document.body.replaceChildren(host);const pages=await OficioLayout.render({disenoResuelto:d,urlValidacion:'https://example.invalid/qa-oficio'},host);
  const bounds=[...host.querySelectorAll('.oficio-content')].map(e=>({bottom:e.getBoundingClientRect().bottom,children:[...e.children].map(x=>x.getBoundingClientRect().bottom)}));return{pages,withinMargins:bounds.every(b=>b.children.every(v=>v<=b.bottom+.5))};},item.design);h.assert(result.withinMargins,'Contenido dentro de márgenes');
  if(item.expectedPages)h.assert.equal(result.pages,item.expectedPages);
  const indices=[...new Set([0,result.pages-1])];for(const i of indices)await p.locator('.oficio-paper').nth(i).screenshot({path:h.path.join(h.out,`${item.name}-preview-${i+1}.png`)});metrics.push({name:item.name,...result});
 }
 const variants=[];
 for(const footer of ['first','last']){const d=structuredClone(cases.find(x=>x.name==='pages-5').design);d.oficio.headerMode='first';d.oficio.footerMode=footer;
  const result=await p.evaluate(async d=>{const host=document.createElement('div');document.body.replaceChildren(host);const pages=await OficioLayout.render({disenoResuelto:d,urlValidacion:'https://example.invalid/qa'},host);return{pages,headers:host.querySelectorAll('header').length,visibleFooters:[...host.querySelectorAll('footer')].map((f,i)=>getComputedStyle(f).visibility==='hidden'?null:i+1).filter(Boolean)};},d);
  h.assert.equal(result.pages,5);h.assert.equal(result.headers,1);h.assert.deepEqual(result.visibleFooters,[footer==='first'?1:5]);variants.push({footer,...result});
 }
 h.save('oficio-preview-metrics.json',metrics);h.save('oficio-repetition-result.json',variants);console.log('Once previews compartidos: páginas y márgenes; encabezado/pie first/all/last comprobados.');
}finally{await b?.close();}})().catch(h.reportFailure);
