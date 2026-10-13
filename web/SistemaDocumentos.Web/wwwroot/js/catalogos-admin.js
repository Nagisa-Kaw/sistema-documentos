(() => {
    'use strict';
    const root = document.getElementById('catalogApp'); if (!root) return;
    const $ = id => document.getElementById(id), institutionMode = root.dataset.kind === 'instituciones';
    const base = root.dataset.apiBaseUrl, endpoint = `/api/${root.dataset.kind}`;
    let records = [], institutions = [], types = [], editing = null, detail = null;
    const esc = x => String(x ?? '').replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;').replaceAll("'",'&#39;');
    const current = item => item.versiones[0], active = item => institutionMode ? item.activa : item.activo;
    async function request(url, options = {}) {
        const response = await SistemaDocsUI.fetch(base + url, {credentials:'include', ...options, headers:{...(options.body instanceof FormData ? {} : {'Content-Type':'application/json'}), ...(options.method ? {'X-SistemaDocs-Request':'1'} : {})}});
        const body = response.status === 204 ? null : await response.json().catch(() => null);
        if (!response.ok) throw new Error(body?.detail || (response.status === 401 ? 'Inicia sesión de nuevo.' : body?.title || `No se pudo completar la operación (${response.status}).`));
        return body;
    }
    function notice(message, error=false) { $('catalogNotice').hidden = !message; $('catalogNotice').className = `alert alert-${error?'danger':'info'}`; $('catalogNotice').textContent = message; }
    const institutionName = id => current(institutions.find(x=>x.id===id) || {versiones:[{nombre:'Relación histórica sin determinar'}]}).nombre;
    function render() {
        const search = $('catalogSearch').value.toLocaleLowerCase('es'), state = $('catalogState').value;
        const filtered = records.filter(x=>(!state || String(active(x))===state) && `${current(x).nombre} ${x.codigo || current(x).siglas || ''}`.toLocaleLowerCase('es').includes(search));
        $('catalogRows').innerHTML = filtered.map(x => `<tr><td><strong>${esc(current(x).nombre)}</strong></td><td>${esc(institutionMode ? current(x).siglas : institutionName(x.institucionId)+' / '+x.codigo)}</td><td>${current(x).numero}</td><td><span class="status-badge ${active(x)?'status-active':'status-cancelled'}">${active(x)?'Activo':'Inactivo'}</span></td><td><div class="d-flex flex-wrap gap-1"><button type="button" class="btn btn-light btn-sm" data-detail="${x.id}">Detalle / Historial</button><button type="button" class="btn btn-outline-primary btn-sm" data-edit="${x.id}" ${active(x)?'':'disabled'}>Nueva versión</button><button type="button" class="btn btn-outline-secondary btn-sm" data-state="${x.id}">${active(x)?'Desactivar':'Activar'}</button></div></td></tr>`).join('') || '<tr><td colspan="5">No hay resultados.</td></tr>';
    }
    async function load() {
        root.setAttribute('aria-busy','true');
        $('catalogRows').innerHTML='<tr><td colspan="5">Consultando catálogo…</td></tr>';
        $('catalogNotice').hidden=true;
        try { [institutions,types] = await Promise.all([request('/api/instituciones'),request('/api/tipos-documento')]); records = institutionMode ? institutions : types; render(); }
        catch(error){records=[];$('catalogRows').innerHTML='<tr><td colspan="5">El catálogo no está disponible. Recarga la página para reintentar.</td></tr>';throw error;}
        finally { root.setAttribute('aria-busy','false'); }
    }
    function formatPreview() {
        if (institutionMode) return;
        const digits = Number($('catalogDigits').value) || 6;
        $('catalogFormat').textContent = `{PREFIJO}-{AAAA}-{CONSECUTIVO:${digits}}`;
        $('catalogExample').textContent = `Ejemplo: ${$('catalogPrefix').value || 'PREFIJO'}-${new Date().getUTCFullYear()}-${'1'.padStart(Math.min(12,Math.max(1,digits)),'0')}`;
    }
    function edit(id) {
        editing = records.find(x=>x.id===id) || null;
        $('catalogForm').reset(); $('catalogError').textContent=''; const v=editing && current(editing);
        $('catalogEditTitle').textContent = editing ? `Nueva versión · ${v.nombre}` : institutionMode ? 'Nueva institución' : 'Nuevo tipo documental';
        $('catalogName').value = v?.nombre || '';
        if(institutionMode) {
            for(const [field,key] of [['Acronym','siglas'],['Address','direccion'],['Email','correo'],['Phone','telefono']])$('catalog'+field).value=v?.[key] || '';
        } else {
            $('catalogInstitution').innerHTML = institutions.filter(x=>x.activa || x.id===editing?.institucionId).map(x=>`<option value="${x.id}">${esc(current(x).nombre)}</option>`).join('');
            if(editing)$('catalogInstitution').value=editing.institucionId;
            $('catalogInstitution').disabled=!!editing; $('catalogCode').disabled=!!editing; $('catalogCode').value=editing?.codigo || '';
            $('catalogDescription').value=v?.descripcion || ''; $('catalogPrefix').value=v?.prefijo || '';
            $('catalogDigits').value=v?.formato.match(/CONSECUTIVO:(\d+)/)?.[1] || 6; formatPreview();
        }
        bootstrap.Modal.getOrCreateInstance($('catalogEditModal')).show();
    }
    async function history(id) {
        detail=await request(`${endpoint}/${id}`); const v=current(detail);
        $('catalogHistoryTitle').textContent=`${v.nombre} · ${active(detail)?'Activo':'Inactivo'}`;
        $('catalogHistory').innerHTML=detail.versiones.map(x=>`<article class="border rounded p-3 mb-3"><h6>Versión ${x.numero} · ${esc(x.nombre)}</h6><small>${esc(x.creadoEn.replace('T',' '))} UTC</small><p class="mt-2 mb-1">${esc(institutionMode ? [x.siglas,x.direccion,x.correo,x.telefono].filter(Boolean).join(' · ') : x.descripcion)}</p>${institutionMode ? (x.tieneLogo ? `<img class="catalog-logo" src="${base}/api/instituciones/${id}/versiones/${x.numero}/logo" alt="Logotipo histórico versión ${x.numero}">`:'<small>Sin logo institucional.</small>') : `<code>${esc(x.prefijo)} · ${esc(x.formato)}</code>`}</article>`).join('');
        if(institutionMode) {
            $('catalogHistory').innerHTML += `<h6>Tipos asociados</h6><ul>${types.filter(x=>x.institucionId===id).map(x=>`<li>${esc(current(x).nombre)} (${esc(x.codigo)}) · ${x.activo?'Activo':'Inactivo'}</li>`).join('') || '<li>No hay tipos asociados.</li>'}</ul>`;
            $('catalogLogoForm').hidden=!detail.activa; $('catalogLogoForm').reset(); $('catalogLogoError').textContent='';
        }
        bootstrap.Modal.getOrCreateInstance($('catalogHistoryModal')).show();
    }
    $('catalogForm').addEventListener('submit',async e=>{
        e.preventDefault(); if($('catalogSave').disabled)return; $('catalogSave').disabled=true;
        try {
            let data={nombre:$('catalogName').value.trim(),versionEsperada:editing ? current(editing).numero : 0};
            if(institutionMode)for(const [field,key] of [['Acronym','siglas'],['Address','direccion'],['Email','correo'],['Phone','telefono']])data[key]=$('catalog'+field).value.trim() || null;
            else {data={...data,descripcion:$('catalogDescription').value.trim() || null,prefijo:$('catalogPrefix').value,formato:$('catalogFormat').textContent}; if(!editing)data={codigo:$('catalogCode').value,institucionId:Number($('catalogInstitution').value),datos:data};}
            await request(endpoint+(editing?`/${editing.id}/versiones`:''),{method:'POST',body:JSON.stringify(data)});
            bootstrap.Modal.getInstance($('catalogEditModal')).hide(); await load(); notice('Configuración guardada. Los registros históricos permanecen intactos.');
        }catch(error){$('catalogError').textContent=error.message;}finally{$('catalogSave').disabled=false;}
    });
    $('catalogRows').addEventListener('click',async e=>{
        const b=e.target.closest('button');if(!b||b.disabled)return;b.disabled=true;
        try {
            if(b.dataset.edit)edit(Number(b.dataset.edit));
            if(b.dataset.detail)await history(Number(b.dataset.detail));
            if(b.dataset.state){const item=records.find(x=>x.id===Number(b.dataset.state));if(confirm(`${active(item)?'Desactivar':'Activar'} ${current(item).nombre}. Los documentos históricos no cambiarán. ¿Continuar?`)){await request(`${endpoint}/${item.id}/estado`,{method:'POST',body:JSON.stringify({activo:!active(item)})});await load();notice('Estado actualizado.');}}
        }catch(error){notice(error.message,true);}finally{b.disabled=false;}
    });
    $('catalogLogoForm')?.addEventListener('submit',async e=>{
        e.preventDefault();if($('catalogUpload').disabled)return;$('catalogUpload').disabled=true;
        try {const file=$('catalogLogo').files[0];if(!file || file.size>2*1024*1024)throw new Error('Selecciona un PNG de hasta 2 MB.');const body=new FormData();body.append('archivo',file);body.append('versionEsperada',current(detail).numero);await request(`/api/instituciones/${detail.id}/logo`,{method:'POST',body});await load();await history(detail.id);notice('Logotipo guardado en una nueva versión.');}
        catch(error){$('catalogLogoError').textContent=error.message;}finally{$('catalogUpload').disabled=false;}
    });
    $('catalogNew').addEventListener('click',()=>edit(null)); $('catalogSearch').addEventListener('input',render); $('catalogState').addEventListener('change',render);
    $('catalogPrefix')?.addEventListener('input',formatPreview);$('catalogDigits')?.addEventListener('input',formatPreview);
    load().catch(error=>notice(error.message,true));
})();
