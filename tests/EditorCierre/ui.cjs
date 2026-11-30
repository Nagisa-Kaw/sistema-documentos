// Interfaz real sin persistir cambios en API: controles, historial y compatibilidad anterior.
const h=require('../Produccion/helpers.cjs'),{chromium}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const apiUrl='http://localhost:5157',webUrl='http://localhost:5187';
const offline=process.argv.includes('--offline');
const channel=process.env.EDITOR_QA_BROWSER||'chrome';
(async()=>{let api,web,b;try{
 if(!offline){api=await h.start('api',5157,{Lotes__WorkerEnabled:'false',Cors__AllowedOrigins__0:webUrl},'editor-ui-api');web=await h.start('web',5187,{Api__BaseUrl:apiUrl},'editor-ui-web');await api.ready();await web.ready();}
 b=await chromium.launch({channel,headless:true});const ctx=await b.newContext({viewport:{width:1440,height:1000}});const page=await ctx.newPage(),errors=[];page.on('pageerror',e=>{errors.push(e.name);h.save('ui-browser-errors-private.json',{name:e.name,message:e.message,stack:e.stack});});
 await page.addInitScript(()=>{let fn;Object.defineProperty(window,'initializeInstitutionalEditor',{get(){return fn;},set(value){fn=args=>{window.qaEditor=args;value(args);};}});});
 if(offline){
  // Harness de controles sin autenticación/API: jamás se utiliza como sustituto del smoke real con Identity.
  const root=h.path.join(h.repo,'web/SistemaDocumentos.Web/wwwroot');
  let html=h.fs.readFileSync(h.path.join(h.repo,'web/SistemaDocumentos.Web/Views/Plantillas/Index.cshtml'),'utf8').replace(/^@\{[\s\S]*?\}\s*/,'').replace('@ViewData["ApiBaseUrl"]','').split('@section Scripts')[0];
  html='<!doctype html><head><link rel="stylesheet" href="/lib/bootstrap/dist/css/bootstrap.min.css"><link rel="stylesheet" href="/css/site.css"></head><body>'+html;
  for(const file of ['lib/bootstrap/dist/js/bootstrap.bundle.min.js','lib/fabric/fabric.min.js','js/documento-layout.js','lib/qrcode/qrcode.js','lib/jspdf/jspdf.umd.min.js','js/plantillas-institucionales.js','js/plantillas-editor.js'])html+='<script src="/'+file+'"></script>';
  html+='</body>';
  await page.route('**/*',route=>{const url=new URL(route.request().url());if(url.pathname==='/Plantillas')return route.fulfill({contentType:'text/html',body:html});const path=h.path.resolve(root,'.'+url.pathname);if(!path.startsWith(root+h.path.sep)||!h.fs.existsSync(path))return route.abort();return route.fulfill({path,contentType:path.endsWith('.js')?'text/javascript':path.endsWith('.css')?'text/css':'application/octet-stream'});});
  await page.goto(webUrl+'/Plantillas');await page.waitForFunction(()=>window.qaEditor);
 }else{
  let logged=false;for(let attempt=0;attempt<3&&!logged;attempt++){await page.goto(webUrl+'/Cuenta/Login');await page.locator('#Email').fill(h.credentials('Admin').email);await page.locator('#Password').fill(h.credentials('Admin').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();try{await page.waitForURL(webUrl+'/',{timeout:8000});logged=true;}catch{await h.pause(1500);}}h.assert(logged,'Local login unavailable');
  await page.goto(webUrl+'/Plantillas');await page.waitForFunction(()=>window.qaEditor&&window.SistemaDocumentosPlantillasApi.isReady);
 }
 let checks=0;const ok=(value,label)=>{if(!value)console.error('Fallo: '+label);h.assert(value,label);checks++;};
 const property=async(id,value)=>{await page.locator('#'+id).fill(String(value));await page.locator('#'+id).dispatchEvent('change');};
 await page.locator('[data-editor-action="add-text"]').click();
 // Mouse real sobre los controles de Fabric (no modificación directa de escala/ángulo).
 const handle=async key=>page.evaluate(key=>{const e=qaEditor,o=e.canvas.getActiveObject();o.setCoords();const r=e.canvas.upperCanvasEl.getBoundingClientRect(),p=key==='center'?fabric.util.transformPoint(o.getCenterPoint(),e.canvas.viewportTransform):o.oCoords[key];return {x:r.left+p.x,y:r.top+p.y,left:o.left,top:o.top,scaleX:o.scaleX,angle:o.angle};},key);
 await page.locator('.template-canvas-frame').scrollIntoViewIfNeeded();
 const drag=await handle('center');await page.mouse.move(drag.x,drag.y);await page.mouse.down();await page.mouse.move(drag.x+35,drag.y+25,{steps:8});await page.mouse.up();
 ok(await page.evaluate(before=>{const o=qaEditor.canvas.getActiveObject();return Math.abs(o.left-before.left)>1||Math.abs(o.top-before.top)>1;},drag),'Mouse drag');
 const resize=await handle('br');await page.mouse.move(resize.x,resize.y);await page.mouse.down();await page.mouse.move(resize.x+25,resize.y+10,{steps:8});await page.mouse.up();
 ok(await page.evaluate(before=>Math.abs(qaEditor.canvas.getActiveObject().scaleX-before.scaleX)>.01,resize),'Mouse resize');
 const rotate=await handle('mtr');await page.mouse.move(rotate.x,rotate.y);await page.mouse.down();await page.mouse.move(rotate.x+45,rotate.y+25,{steps:8});await page.mouse.up();
 ok(await page.evaluate(before=>Math.abs(qaEditor.canvas.getActiveObject().angle-before.angle)>1,rotate),'Mouse rotate');
 await page.evaluate(()=>{const e=qaEditor,o=e.canvas.getActiveObject();o.set({angle:0,scaleX:1,scaleY:1,left:100,top:100});o.setCoords();e.canvas.requestRenderAll();});
 const first=await page.evaluate(()=>JSON.parse(qaEditor.createSnapshot()).canvas.objects[0]);
 await page.locator('#paperFormat').selectOption('oficio');await page.locator('#paperOrientation').selectOption('landscape');
 ok(await page.evaluate(before=>{const o=JSON.parse(qaEditor.createSnapshot()).canvas.objects[0];return ['left','top','scaleX','scaleY','angle'].every(k=>o[k]===before[k]);},first),'Paper did not move objects');
 await page.locator('.template-page-settings summary').click();await property('paperWidthMm',180);await property('paperHeightMm',240);
 ok((await page.locator('#paperFormat').inputValue())==='custom','Custom');
 await page.locator('#toggleGrid').click();await property('gridSpacing',20);await page.locator('#snapToGrid').check();
 const grid=[];for(const z of [.5,1,1.5]){grid.push(await page.evaluate(z=>{const e=qaEditor;e.state.zoom=z-.1;document.getElementById('zoomIn').click();return {zoom:e.state.zoom,size:parseFloat(document.getElementById('templateCanvasOverlay').style.getPropertyValue('--template-grid-size'))};},z));}
 ok(grid.every(x=>Math.abs(x.size-20*x.zoom)<.001),'Zoomed grid');
 const snap=await page.evaluate(()=>{const e=qaEditor,o=e.canvas.getObjects()[0];e.state.zoom=1;e.canvas.setZoom(1);const result=[];for(const enabled of [false,true]){e.state.snapToGrid=enabled;const box=o.getBoundingRect();o.set({left:o.left+83-box.left,top:o.top+183-box.top});o.setCoords();e.canvas.fire('object:moving',{target:o});result.push(o.getBoundingRect().left);}e.state.snapToGrid=true;return result;});
 h.save('grid-snap-result.json',snap);ok(Math.abs(snap[0]-83)<.01&&Math.abs(snap[1]-80)<.01,'Grid snapping independent');
 ok(await page.evaluate(()=>{const e=qaEditor,o=e.canvas.getObjects()[0];o.set({left:o.left+e.state.pageWidth/2-o.getCenterPoint().x+2,top:100});o.setCoords();e.canvas.fire('object:moving',{target:o});return Math.abs(o.getCenterPoint().x-e.state.pageWidth/2)<.01&&e.state.activeGuides.some(g=>g.orientation==='vertical');}),'Center guide priority over grid');
 await page.locator('.template-text-details summary').nth(0).click();await page.locator('.template-text-details summary').nth(1).click();
 await page.locator('#propertyBold').check();await page.locator('#propertyItalic').check();await page.locator('#propertyUnderline').check();
 await property('propertyLineHeight',1.4);await property('propertyCharSpacing',90);await property('propertyOpacity',.8);await page.locator('#propertyTextTransform').selectOption('uppercase');
 await page.locator('#propertyAutoFit').check();await page.locator('#propertyAutoCenter').check();await property('propertyWidth',300);await property('propertyHeight',48);await property('propertyMinFontSize',10);
 await property('propertyText','José Antonio de la Peña Muñoz Hernández Rodríguez');
 const snapshot=await page.evaluate(()=>JSON.parse(qaEditor.createSnapshot()));
 ok(snapshot.canvas.objects[0].data.textLayout.sourceText.startsWith('José'),'Source text preserved');
 await page.evaluate(s=>qaEditor.restoreSnapshot(JSON.stringify(s)),snapshot);
 const reopened=await page.evaluate(()=>JSON.parse(qaEditor.createSnapshot()));
 h.save('ui-roundtrip.json',{before:snapshot,after:reopened});
 const comparable=objects=>objects.map(o=>{const copy=structuredClone(o);if(!copy.isBackground)delete copy.isBackground;return copy;});
 ok(JSON.stringify(comparable(reopened.canvas.objects))===JSON.stringify(comparable(snapshot.canvas.objects)),'JSON reopen exact (optional false default)');
 // El ajuste de tipografía no reposiciona una caja fuera de página tras cambiar formato.
 const outside=await page.evaluate(()=>{const e=qaEditor,o=e.canvas.getObjects()[0];e.canvas.setActiveObject(o);o.set({left:-25,top:40});o.setCoords();return [o.left,o.top];});
 await page.locator('#propertyTextTransform').selectOption('lowercase');await property('propertyFontSize',28);
 ok(await page.evaluate(before=>{const o=qaEditor.canvas.getObjects()[0];return o.left===before[0]&&o.top===before[1];},outside),'Typography never moves box');
 await page.evaluate(s=>qaEditor.restoreSnapshot(JSON.stringify(s)),snapshot);
 await page.evaluate(()=>qaEditor.canvas.setActiveObject(qaEditor.canvas.getObjects()[0]));await page.locator('#duplicateSelection').click();
 ok(await page.evaluate(()=>qaEditor.canvas.getObjects().length===2&&qaEditor.canvas.getObjects().every(o=>o.data.textLayout.autoFit)),'Duplicate layout');
 await page.evaluate(()=>{const e=qaEditor;e.canvas.setActiveObject(new fabric.ActiveSelection(e.canvas.getObjects(),{canvas:e.canvas}));});
 await page.locator('#groupSelection').click();ok(await page.evaluate(()=>qaEditor.canvas.getObjects()[0].getObjects().every(o=>o.data.textLayout.autoFit)),'Group layout');
 await page.locator('#ungroupSelection').click();ok(await page.evaluate(()=>qaEditor.canvas.getObjects().length===2),'Ungroup');
 await page.locator('#undoTemplate').click();await h.pause(300);ok(await page.evaluate(()=>qaEditor.canvas.getObjects().length===1),'Undo group');
 await page.locator('#redoTemplate').click();await h.pause(300);ok(await page.evaluate(()=>qaEditor.canvas.getObjects().length===2),'Redo group');
 await page.evaluate(()=>{const e=qaEditor;const duplicate=e.canvas.getObjects()[1];e.canvas.remove(duplicate);e.canvas.setActiveObject(e.canvas.getObjects()[0]);});
 await page.locator('#previewTemplate').click();await page.locator('#templatePreviewModal').waitFor({state:'visible'});await h.pause(300);await page.screenshot({path:h.path.join(h.out,'editor-preview.png'),fullPage:true});await page.locator('#templatePreviewModal .btn-close').click();await page.locator('#templatePreviewModal').waitFor({state:'hidden'});await page.locator('.modal-backdrop').waitFor({state:'detached'});await page.screenshot({path:h.path.join(h.out,'editor-laptop.png'),fullPage:true});
 if(!offline){const legacyList=(await ctx.request.get(apiUrl+'/api/plantillas')).ok();ok(legacyList,'Legacy API');}
 const bad=structuredClone(snapshot);bad.pageWidth=0;ok(await page.evaluate(async s=>{try{await qaEditor.restoreSnapshot(JSON.stringify(s));return false;}catch{return true;}},bad),'Corrupt design rejected');
 await page.locator('[data-editor-action="add-text"]').click();await page.locator('[data-editor-action="add-text"]').click();
 await page.evaluate(()=>{const e=qaEditor;const objects=e.canvas.getObjects();e.canvas.discardActiveObject();objects.forEach((o,i)=>{o.set({scaleX:.25,scaleY:.25,left:100+i*i*70,top:100+i*i*60});o.setCoords();});e.canvas.setActiveObject(new fabric.ActiveSelection(objects,{canvas:e.canvas}));});
 for(const axis of ['Horizontal','Vertical']){await page.locator('#distribute'+axis).click();ok(await page.evaluate(axis=>{const boxes=qaEditor.canvas.getObjects().map(o=>o.getBoundingRect()).sort((a,b)=>axis==='Horizontal'?a.left-b.left:a.top-b.top);const start=b=>axis==='Horizontal'?b.left:b.top,size=b=>axis==='Horizontal'?b.width:b.height;const a=start(boxes[1])-start(boxes[0])-size(boxes[0]),b=start(boxes[2])-start(boxes[1])-size(boxes[1]);return Math.abs(a-b)<.05;},axis),'Existing distribution '+axis);}
 await page.evaluate(s=>qaEditor.restoreSnapshot(JSON.stringify(s)),snapshot);
 await page.locator('summary').filter({hasText:'Formas y tablas'}).click();
 for(const kind of ['rect','circle','line','table','header','footer','qr']){
  const count=await page.evaluate(()=>qaEditor.canvas.getObjects().length);await page.locator(`[data-institution="${kind}"]`).click();await page.waitForFunction(n=>qaEditor.canvas.getObjects().length>n,count);
  ok(await page.evaluate(kind=>qaEditor.canvas.getObjects().at(-1).data.kind===kind,kind),'Existing '+kind);
 }
 const image=await page.evaluate(()=>{const c=document.createElement('canvas');c.width=120;c.height=50;const p=c.getContext('2d');p.fillStyle='#2452a6';p.fillRect(8,8,104,34);return c.toDataURL().split(',')[1];});
 for(const kind of ['signature','stamp']){
  await page.locator(`[data-institution="${kind}"]`).click();const count=await page.evaluate(()=>qaEditor.canvas.getObjects().length);
  await page.locator('#institutionImage').setInputFiles({name:'synthetic-qa.png',mimeType:'image/png',buffer:Buffer.from(image,'base64')});await page.waitForFunction(n=>qaEditor.canvas.getObjects().length>n,count);ok(await page.evaluate(kind=>qaEditor.canvas.getObjects().at(-1).data.kind===kind,kind),'Existing '+kind);
 }
 for(const input of ['imageUpload','backgroundUpload']){
  await page.locator('#'+input).setInputFiles({name:'synthetic-logo-qa.png',mimeType:'image/png',buffer:Buffer.from(image,'base64')});await h.pause(250);
  ok(await page.evaluate(background=>qaEditor.canvas.getObjects().some(o=>background?o.isBackground:o.data?.kind==='image'),input==='backgroundUpload'),'Existing '+input);
 }
 const all=await page.evaluate(()=>qaEditor.createSnapshot());await page.evaluate(s=>qaEditor.restoreSnapshot(s),all);
 ok(await page.evaluate(()=>qaEditor.canvas.getObjects().filter(o=>['signature','stamp','qr','header','footer','table'].includes(o.data?.kind)).length===6),'Institutional JSON roundtrip');
 await page.evaluate(s=>qaEditor.restoreSnapshot(JSON.stringify(s)),snapshot);
 await page.evaluate(()=>qaEditor.canvas.setActiveObject(qaEditor.canvas.getObjects()[0]));await property('propertyText','Ñ'.repeat(250));
 ok(await page.locator('#pageOverflowWarning').isVisible(),'Overflow is visible, not clipped');
 await page.evaluate(s=>qaEditor.restoreSnapshot(JSON.stringify(s)),snapshot);
 const before=await page.evaluate(()=>qaEditor.createSnapshot());for(let i=0;i<12;i++){await page.locator('#paperFormat').selectOption(i%2?'a4':'oficio');await page.locator('#toggleGrid').click();}
 ok(await page.locator('.template-canvas-frame canvas').count()===2,'No canvas accumulation');
 const previousFormat=await page.locator('#paperFormat').inputValue();await page.locator('#paperFormat').selectOption('letter');await h.pause(300);await page.locator('#undoTemplate').click();await page.waitForFunction(f=>qaEditor.state.format===f,previousFormat);ok(await page.locator('#paperFormat').inputValue()===previousFormat,'Undo paper');await page.locator('#redoTemplate').click();await page.waitForFunction(()=>qaEditor.state.format==='letter');ok(await page.locator('#paperFormat').inputValue()==='letter','Redo paper');
 await page.evaluate(s=>qaEditor.restoreSnapshot(JSON.stringify(s)),snapshot);await page.evaluate(()=>qaEditor.canvas.setActiveObject(qaEditor.canvas.getObjects()[0]));
 const minimumBefore=await page.evaluate(()=>qaEditor.canvas.getActiveObject().data.textLayout.minFontSize);
 await property('propertyMinFontSize',50);
 const minimumAfter=await page.evaluate(()=>({canonical:qaEditor.canvas.getActiveObject().data.textLayout.minFontSize,field:Number(document.getElementById('propertyMinFontSize').value)}));
 h.save('invalid-minimum-result.json',{before:minimumBefore,attempted:50,after:minimumAfter});
 ok(minimumAfter.canonical===minimumBefore&&minimumAfter.field===minimumBefore,'Minimum greater than base is rejected and prior valid value retained');
 const fontField=page.locator('#propertyFontSize');
 const baseBefore=await page.evaluate(()=>qaEditor.canvas.getActiveObject().data.textLayout.baseFontSize);
 await fontField.fill('');await fontField.pressSequentially('14.5',{delay:100});await h.pause(250);
 ok(await fontField.inputValue()==='14.5','Decimal typing is not overwritten before commit');
 ok(await page.evaluate(()=>qaEditor.canvas.getActiveObject().data.textLayout.baseFontSize)===baseBefore,'Typing does not apply partial numeric values');
 await fontField.press('Enter');
 ok(await page.evaluate(()=>qaEditor.canvas.getActiveObject().data.textLayout.baseFontSize)===14.5,'Complete decimal applies on Enter');
 await fontField.fill('0');await fontField.press('Enter');
 ok(await fontField.getAttribute('aria-invalid')==='true'&&await page.evaluate(()=>qaEditor.canvas.getActiveObject().data.textLayout.baseFontSize)===14.5,'Invalid zero font size is not applied');
 await fontField.press('Escape');ok(await fontField.inputValue()==='14.5','Escape restores the previous valid number');
 await property('propertyRotation',-12.5);ok(await page.evaluate(()=>qaEditor.canvas.getActiveObject().angle)===-12.5,'Allowed negative decimal rotation');
 await property('propertyRotation',0);ok(await page.evaluate(()=>qaEditor.canvas.getActiveObject().angle)===0,'Zero rotation applies');
 await property('propertyOpacity',0);ok(await page.evaluate(()=>qaEditor.canvas.getActiveObject().opacity)===0,'Zero opacity applies');
 ok(errors.length===0,'No JS errors');h.save(offline?`ui-offline-${channel}-result.json`:'ui-result.json',{checks,grid,errors,offline,channel});console.log(JSON.stringify({checks,errors:errors.length,offline,channel}));
 }finally{await b?.close();await web?.stop();await api?.stop();}})().catch(h.reportFailure);
