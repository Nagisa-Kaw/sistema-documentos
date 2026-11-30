/* Marcador institucional: referencia fija, nunca copia una imagen de firma al JSON. */
window.initializeSignerEditor = editor => {
    'use strict';
    const { root, canvas, fabric, state, showStatus, getSelectedObject, assignObjectMetadata,
        setObjectData, isObjectLocked, fitObjectInsidePage, keepObjectsInsidePage,
        getNextElementPosition, flushPendingHistory, commitCanvasChange } = editor;
    const api = root.dataset.apiBaseUrl, $ = id => document.getElementById(id);
    const esc = x => String(x ?? '').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
    let options = [], busy = false;
    const block = document.createElement('details'); block.className='sd-disclosure institutional-signer';
    block.innerHTML=`<summary><i class="fa-solid fa-chevron-right sd-chevron" aria-hidden="true"></i><span>Firmante institucional</span></summary><div class="sd-disclosure-body"><p class="sd-help">Referencia controlada, diferente de una imagen decorativa.</p>
        <button type="button" class="sd-tool-button" id="addSignerMarker"><i class="fa-solid fa-file-signature" aria-hidden="true"></i><span>Agregar espacio de firmante</span></button>
        <small>La firma real se resuelve al emitir. Vista previa y PDF del editor muestran un marcador, no una firma aplicada.</small></div>`;
    root.querySelector('.template-future-note').before(block);
    const panel=document.createElement('fieldset');panel.className='template-property-group';panel.hidden=true;
    panel.innerHTML=`<legend>Firmante institucional</legend>
        <label>Identificador del espacio<input id="signerMarkerKey" maxlength="80" class="form-control form-control-sm" placeholder="FIRMA_DIRECTOR"></label>
        <label>Firmante y versión fija<select id="signerMarkerChoice" class="form-select form-select-sm"></select></label>
        <button type="button" class="btn btn-light btn-sm" id="refreshSignerOptions">Actualizar catálogo</button>
        <div class="signer-flags">
            <label class="editor-check"><input class="form-check-input" type="checkbox" id="signerShowImage"> Firma</label><label class="editor-check"><input class="form-check-input" type="checkbox" id="signerShowName"> Nombre</label>
            <label class="editor-check"><input class="form-check-input" type="checkbox" id="signerShowPosition"> Cargo</label><label class="editor-check"><input class="form-check-input" type="checkbox" id="signerShowInstitution"> Institución</label>
            <label class="editor-check"><input class="form-check-input" type="checkbox" id="signerShowSeal"> Sello (si existe)</label>
        </div>
        <label>Tamaño del texto<input id="signerTextSize" class="form-control form-control-sm" type="number" min="6" max="40" value="13"></label>
        <label>Color<input id="signerTextColor" class="form-control form-control-color" type="color" value="#1f2937"></label>
        <button type="button" class="btn btn-primary btn-sm" id="applySignerMarker">Aplicar configuración</button>
        <small>Una publicación fija esta versión. Para cambiarla crea una nueva versión de plantilla. No se selecciona automáticamente por cargo.</small>`;
    root.querySelector('.template-layers-section').before(panel);
    const flags={signerShowImage:'mostrarFirma',signerShowName:'mostrarNombre',signerShowPosition:'mostrarCargo',signerShowInstitution:'mostrarInstitucion',signerShowSeal:'mostrarSello'};
    const defaultFlags={mostrarFirma:true,mostrarNombre:true,mostrarCargo:true,mostrarInstitucion:false,mostrarSello:false};
    const listOptions = current => { $('signerMarkerChoice').innerHTML='<option value="">Selecciona una firma vigente</option>'+options.map(o=>`<option value="${o.firmaId}">${esc(o.nombre)} · ${esc(o.cargo)} · firma v${o.firmaVersion} · ${esc(o.institucion)}</option>`).join('');
        if(current && !options.some(o=>o.firmaId===current))$('signerMarkerChoice').add(new Option(`Firma ${current} no disponible; revisa vigencia`,String(current)));
        $('signerMarkerChoice').value=current?String(current):''; };
    const refresh=()=>{const object=getSelectedObject();panel.hidden=object?.data?.kind!=='firmante';if(panel.hidden)return;
        const data=object.data; $('signerMarkerKey').value=data.marcador || '';listOptions(data.firmaId);
        for(const [id,key] of Object.entries(flags))$(id).checked=data[key]??defaultFlags[key];
        $('signerTextSize').value=data.firmanteFontSize || 13; $('signerTextColor').value=data.firmanteColor || '#1f2937';
        panel.querySelectorAll('input,select,button').forEach(x=>x.disabled=isObjectLocked(object));
    };
    const load=async()=>{const response=await SistemaDocsUI.fetch(api+'/api/firmantes/opciones',{credentials:'include'});
        if(!response.ok)throw new Error('Tu sesión no puede consultar firmantes o la API no está disponible.');options=await response.json();refresh();};
    $('addSignerMarker').addEventListener('click',async()=>{
        if(busy || state.isRestoring)return;busy=true;
        try{
            await load();flushPendingHistory();canvas.discardActiveObject();
            const frame=new fabric.Rect({left:0,top:0,originX:'center',originY:'center',width:300,height:170,fill:'#f8fafc',stroke:'#94a3b8',strokeWidth:0,rx:4,ry:4});
            const text=new fabric.Textbox('FIRMANTE INSTITUCIONAL\nFirma resuelta al emitir\nSelecciona una versión en propiedades', {left:0,top:0,originX:'center',originY:'center',width:280,fontSize:13,fontFamily:'Arial',fill:'#1e3a5f',textAlign:'center'});
            const group=new fabric.Group([frame,text],{originX:'center',originY:'center',subTargetCheck:false,interactive:false});
            assignObjectMetadata(group,'firmante');setObjectData(group,{name:'Firmante institucional',modo:'fijo',marcador:'FIRMA_'+crypto.randomUUID().slice(0,8).toUpperCase(),firmaId:null,...defaultFlags,firmanteFontSize:13,firmanteColor:'#1f2937'});
            fitObjectInsidePage(group);group.set(getNextElementPosition(group));keepObjectsInsidePage([group]);canvas.add(group);canvas.setActiveObject(group);commitCanvasChange();refresh();
            showStatus('Configura el identificador y la versión de firma antes de publicar.','success');
        }catch(e){showStatus(e.message,'error');}finally{busy=false;}
    });
    $('refreshSignerOptions').addEventListener('click',()=>load().catch(e=>showStatus(e.message,'error')));
    $('applySignerMarker').addEventListener('click',()=>{
        const object=getSelectedObject();if(object?.data?.kind!=='firmante' || isObjectLocked(object))return;
        const marker=$('signerMarkerKey').value.trim().toUpperCase();const id=Number($('signerMarkerChoice').value);
        if(!/^[A-Z][A-Z0-9_]{0,79}$/.test(marker) || !options.some(o=>o.firmaId===id)){showStatus('Indica un identificador válido y una firma vigente.','error');return;}
        flushPendingHistory();const option=options.find(o=>o.firmaId===id);
        const data={modo:'fijo',marcador:marker,firmaId:id,name:'Firmante · '+marker,firmanteFontSize:Math.min(40,Math.max(6,Number($('signerTextSize').value)||13)),firmanteColor:$('signerTextColor').value};
        for(const [key,value] of Object.entries(flags))data[value]=$(key).checked;
        setObjectData(object,data);
        const label=object.getObjects().find(x=>x.type==='textbox');if(label)label.set('text',`${marker}\n${option.nombre}\n${option.cargo}\nFirma v${option.firmaVersion} · se aplica al emitir`);
        object.set('dirty',true);commitCanvasChange();showStatus('Referencia institucional configurada. No contiene la imagen original.','success');
    });
    root.addEventListener('editor:selection',refresh);
};
