// QA synthetic data only; files outside repo. Browser lays out identical DOM for preview.
const h = require('../Produccion/helpers.cjs'), { chromium } = require(process.env.PLAYWRIGHT_MODULE_PATH || 'playwright');
(async () => { let b; try {
 b = await chromium.launch({channel:'chrome',headless:true}); const p=await b.newPage();
 await p.addScriptTag({path:h.path.join(h.repo,'web/SistemaDocumentos.Web/wwwroot/js/oficio-layout.js')});
 const base=await p.evaluate(()=>OficioLayout.defaults()); base.oficio.fields={membrete:'INSTITUCIÓN QA AISLADA',numero:'Oficio QA / muestra',lugarFecha:'Ciudad QA, 2 de octubre de 2026',destinatario:'María López',cargoDestinatario:'Responsable de actividades',institucionDestinatario:'Institución destinataria QA',asunto:'Aviso institucional',cierre:'Atentamente',pie:'SistemaDocumentos · QA aislada'};
 base.oficio.body={ops:[{insert:'Párrafo con acentos: ñ, educación y símbolos. ',attributes:{bold:true}},{insert:'Texto cursivo ',attributes:{italic:true}},{insert:'y subrayado.',attributes:{underline:true}},{insert:'\n',attributes:{align:'justify',lineHeight:1.5}},
 {insert:'Sitio institucional',attributes:{link:'https://example.invalid/institucion'}},{insert:'\n'},{insert:'Primer punto\n',attributes:{list:'bullet'}},{insert:'Segundo punto\n',attributes:{list:'bullet'}},{insert:'Elemento uno\n',attributes:{list:'ordered'}},{insert:'Elemento dos\n',attributes:{list:'ordered'}}]};
 const cases=[{name:'one-page',design:structuredClone(base),expectedPages:1}];
 for(const count of [2,5,20]) {const d=structuredClone(base);d.oficio.body.ops=[];for(let i=1;i<=count;i++){d.oficio.body.ops.push({insert:`PÁGINA QA ${i}: texto institucional claro, sin emisión ni datos históricos.\n`});if(i<count)d.oficio.body.ops.push({insert:{pageBreak:true}});}cases.push({name:'pages-'+count,design:d,expectedPages:count});}
 const words='La comunicación institucional conserva sus párrafos y respeta los márgenes. Educación, información y colaboración con la comunidad. '.split(/\s+/).filter(Boolean);
 for(const n of [500,2000,5000]){const d=structuredClone(base);d.oficio.body.ops=[{insert:Array.from({length:n},(_,i)=>words[i%words.length]).join(' ')+'\n',attributes:{align:'justify'}}];cases.push({name:'words-'+n,design:d});}
 for(const [name,w,hh]of [['a4-landscape',841.89,595.28],['oficio',612.2835,963.7795],['custom',650,850]]){const d=structuredClone(base);d.pageWidth=w;d.pageHeight=hh;d.format=name==='oficio'?'oficio':'custom';cases.push({name,design:d});}
 const x=structuredClone(base);x.oficio.body={ops:[{insert:'<script>alert(1)</script> <img src=x onerror=alert(1)> <iframe src=x>\n'}]};cases.push({name:'literal-xss',design:x,expectedPages:1});
 h.save('oficio-cases.json',cases);console.log('Once casos sintéticos externos: 1/2/5/20 páginas, 500/2000/5000 palabras, formatos y XSS literal.');
 }finally{await b?.close();}})().catch(h.reportFailure);
