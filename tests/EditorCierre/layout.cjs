const h=require('../Produccion/helpers.cjs'),{chromium}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
(async()=>{let browser;try{
 browser=await chromium.launch({channel:'chrome',headless:true});const page=await browser.newPage();
 for(const file of ['lib/fabric/fabric.min.js','lib/qrcode/qrcode.js','lib/jspdf/jspdf.umd.min.js','js/documento-layout.js','js/documento-renderer.js'])await page.addScriptTag({path:h.path.join(h.repo,'web/SistemaDocumentos.Web/wwwroot',file)});
 const result=await page.evaluate(async()=>{
  const f=window.fabric,l=window.DocumentoLayout;f.FabricObject.customProperties=['id','data','isBackground'];
  const names=['ANA LÓPEZ','MARÍA FERNANDA GARCÍA LÓPEZ','JOSÉ ANTONIO DE LA PEÑA MUÑOZ HERNÁNDEZ RODRÍGUEZ','Ñ','Á'.repeat(50),'A'.repeat(100),'Ñ'.repeat(250),'línea uno\nlínea dos','<script>window.xss=true</script>','<img onerror="window.xss=true">'];
  const sizes=[],cases=[];
  const text=(source,extra={})=>new f.Textbox(source,{originX:'left',originY:'top',left:60,top:130,width:360,fontFamily:'Arial',fontSize:36,lineHeight:1.16,charSpacing:0,fill:'#183653',data:{textLayout:{sourceText:source,baseFontSize:36,minFontSize:10,boxWidth:360,boxHeight:48,autoFit:true,autoCenter:true,textTransform:'normal',fontFamily:'Arial',textAlign:'left'}},...extra});
  for(const name of names){const o=text(name),before=[o.left,o.top,o.width,o.height];l.applyText(o);const clone=await o.clone();
   if(o.fontSize<10||o.fontSize>36||JSON.stringify(before)!==JSON.stringify([o.left,o.top,o.width,o.height]))throw Error('Fit bounds');
   if(clone.data.textLayout.sourceText!==name)throw Error('Clone lost source');sizes.push({name,fontSize:o.fontSize,overflow:o.__textOverflow,height:o.height,content:o.__textContentHeight});}
  if(sizes[0].fontSize!==36||sizes[1].fontSize>=36||sizes[2].fontSize>=sizes[1].fontSize||sizes[6].fontSize!==10)throw Error('Acceptance names');
  if(window.xss)throw Error('Text executed');
  const formats=[['carta-v',612,792],['carta-h',792,612],['a4-v',595.28,841.89],['a4-h',841.89,595.28],['oficio-v',l.formats.oficio.width,l.formats.oficio.height],['oficio-h',l.formats.oficio.height,l.formats.oficio.width],['custom',l.mmToPt(180),l.mmToPt(240)]];
  for(const[name,w,h]of formats){const c=new f.StaticCanvas(document.createElement('canvas'),{width:w,height:h,backgroundColor:'#fff'});
   c.add(new f.Textbox('CONSTANCIA QA',{originX:'left',originY:'top',left:60,top:40,width:w-120,fontSize:28,fontFamily:'Times New Roman',fontWeight:'bold',fill:'#183653'}),text(names[2]),new f.Line([60,195,w-60,195],{stroke:'#2452a6',strokeWidth:2}),new f.Rect({originX:'left',originY:'top',left:60,top:220,width:100,height:50,fill:'#dbeafe',stroke:'#2452a6',angle:10}),new f.Circle({left:260,top:245,radius:25,fill:'#2452a6',opacity:.5}));
   const styled=text('Mayúsculas: ñ á é',{left:60,top:305,fontStyle:'italic',underline:true,lineHeight:1.5,charSpacing:100,opacity:.8});styled.data.textLayout.textTransform='uppercase';styled.data.textLayout.baseFontSize=22;l.applyText(styled);c.add(styled);
   const canvas=document.createElement('canvas');canvas.width=120;canvas.height=50;const ctx=canvas.getContext('2d');ctx.fillStyle='#2452a6';ctx.font='italic 22px Arial';ctx.fillText('Firma QA',5,30);const img=await f.FabricImage.fromURL(canvas.toDataURL());img.set({originX:'left',originY:'top',left:60,top:h-130,data:{kind:'signature'}});c.add(img);
   c.add(new f.Textbox('Pie institucional QA',{originX:'left',originY:'top',left:60,top:h-40,width:300,fontSize:12,fontFamily:'Arial'}));
   const design={format:'custom',pageWidth:w,pageHeight:h,showGrid:true,gridSize:24,snapToGrid:true,canvas:c.toObject()};l.validate(design);
   const png=c.toDataURL({format:'png',multiplier:3});const prepared={disenoResuelto:design,anchoPt:w,altoPt:h,folio:'QA-EDITOR-ONLY',urlValidacion:'https://example.invalid/qa-editor'};
   const pdf=await window.DocumentoRenderer.renderPdf(prepared);cases.push({name,design,png,pdf});await c.dispose();}
  const old=new f.Textbox('Histórico sin AutoFit',{left:100,top:50,width:280,fontFamily:'Arial',fontSize:22});const json=JSON.stringify(old.toObject());l.applyText(old);if(JSON.stringify(old.toObject())!==json)throw Error('Legacy changed');
  const c=new f.StaticCanvas(document.createElement('canvas'));const t=performance.now();for(let i=0;i<50;i++)c.add(text(names[i%3],{left:i%5*70,top:Math.floor(i/5)*50}));l.applyCanvas(c);c.setZoom(.5);c.renderAll();c.toJSON();const elapsed=performance.now()-t;await c.dispose();
  const empty=text('');l.applyText(empty);if(empty.fontSize!==36||empty.__textOverflow)throw Error('Empty text');
  const samples=[];for(const align of ['left','center','right','justify'])for(const mode of ['normal','uppercase','lowercase']){const o=text('José Álvarez Ñ',{fontWeight:'bold',fontStyle:'italic',underline:true,fill:'#137d48',angle:12,lineHeight:1.4,charSpacing:90,opacity:.8});o.data.textLayout.autoCenter=false;o.data.textLayout.textAlign=align;o.data.textLayout.textTransform=mode;l.applyText(o);const clone=await o.clone();if(clone.data.textLayout.textTransform!==mode||o.textAlign!==align||clone.data.textLayout.sourceText!=='José Álvarez Ñ')throw Error('Typography combination');samples.push({align,mode});}
  const performanceCanvas=new f.StaticCanvas(document.createElement('canvas'),{width:612,height:792});
  for(let i=0;i<50;i++)performanceCanvas.add(text(names[i%3],{left:20+i%5*100,top:20+Math.floor(i/5)*65}));
  const fixture=performanceCanvas.toObject(),timings={};let start=performance.now();await performanceCanvas.loadFromJSON(fixture);l.applyCanvas(performanceCanvas);timings.open50Ms=performance.now()-start;
  start=performance.now();for(const o of performanceCanvas.getObjects()){o.set('left',o.left+1);o.setCoords();}performanceCanvas.renderAll();timings.move50Ms=performance.now()-start;
  start=performance.now();for(const zoom of [.5,1,1.5]){performanceCanvas.setZoom(zoom);performanceCanvas.renderAll();}timings.threeZooms50Ms=performance.now()-start;
  start=performance.now();l.applyCanvas(performanceCanvas);performanceCanvas.renderAll();timings.autoFit50Ms=performance.now()-start;
  start=performance.now();JSON.stringify(performanceCanvas.toObject());timings.serialize50Ms=performance.now()-start;await performanceCanvas.dispose();
  return {sizes,cases,performance50Ms:elapsed,timings,typographyCombinations:samples.length,emptyText:true,xssExecuted:!!window.xss};
 });
 for(const c of result.cases){h.fs.writeFileSync(h.path.join(h.out,c.name+'-preview.png'),Buffer.from(c.png.split(',')[1],'base64'));h.fs.writeFileSync(h.path.join(h.out,c.name+'-preview.pdf'),Buffer.from(c.pdf,'base64'));delete c.png;delete c.pdf;}
 const active=await page.evaluate(()=>{const pdf=new jspdf.jsPDF({unit:'pt',format:[612,792]});pdf.text('QA rechazo',20,20);pdf.addJS('window.qaUnsafe=true;');return pdf.output('datauristring').split(',')[1];});h.fs.writeFileSync(h.path.join(h.out,'active-content-qa.pdf'),Buffer.from(active,'base64'));
 h.save('qa-designs.json',result.cases);delete result.cases;h.save('layout-result.json',result);console.log(JSON.stringify({names:result.sizes.length,formats:7,performance50Ms:result.performance50Ms}));
 }finally{await browser?.close();}})().catch(h.reportFailure);
