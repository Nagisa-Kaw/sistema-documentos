(() => {
    'use strict';
    const root = document.getElementById('firmantesApp'); if (!root) return;
    const api = root.dataset.apiBaseUrl, $ = id => document.getElementById(id);
    const esc = x => String(x ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
    let signers = [], selected = null, editing = null, busy = false;
    const imageUrls = [];
    const request = async (path, method = 'GET', body) => {
        const form = body instanceof FormData;
        const r = await SistemaDocsUI.fetch(api + path, { method, credentials: 'include', headers: {
            ...(method !== 'GET' ? {'X-SistemaDocs-Request':'1'} : {}), ...(body && !form ? {'Content-Type':'application/json'} : {})
        }, body: body ? form ? body : JSON.stringify(body) : undefined });
        if (!r.ok) { const p = await r.json().catch(() => ({})); throw new Error(p.detail || p.title || `Error ${r.status}`); }
        return r.status === 204 ? null : r.json();
    };
    const notice = (message, error = false) => { $('signerNotice').hidden = false; $('signerNotice').textContent = message; $('signerNotice').className = `document-notice ${error ? 'document-notice-error' : ''}`; };
    const run = async action => { if (busy) return; busy = true; root.setAttribute('aria-busy','true');
        try { await action(); } catch (e) { notice(e.message,true); $('signerFormError').textContent = e.message; }
        finally { busy = false; root.removeAttribute('aria-busy'); } };
    const load = async () => {
        signers = await request('/api/firmantes');
        imageUrls.forEach(URL.revokeObjectURL); imageUrls.length = 0;
        $('signerRows').innerHTML = signers.map(s => `<tr><td>${esc(s.nombreCompleto)}<small class="d-block text-muted">Persona v${s.personaVersion} · nombramiento ${s.id}</small></td><td>${esc(s.cargo)}<small class="d-block text-muted">${esc(s.institucion)}</small></td><td>${SistemaDocsUI.badge(s.activo ? s.vigente ? 'Vigente' : 'Fuera de vigencia' : 'Inactivo')}</td><td>${esc(s.inicio)}<br>${esc(s.fin || 'Sin fecha final')}</td><td>${s.firmas.length ? `<img class="signer-thumbnail" data-signature="${s.firmas[0].id}" alt="Firma visual de ${esc(s.nombreCompleto)}"><small class="d-block">Imagen v${s.firmas[0].numero}</small>` : 'Pendiente'}</td><td><div class="d-flex flex-wrap gap-1"><button class="btn btn-light btn-sm" data-view="${s.id}">Ver / Historial</button><button class="btn btn-light btn-sm" data-edit="${s.id}">Editar (nueva versión)</button><button class="btn btn-outline-secondary btn-sm" data-state="${s.id}">${s.activo ? 'Desactivar' : 'Activar'}</button></div></td></tr>`).join('') || '<tr><td colspan="6">No hay firmantes registrados.</td></tr>';
        for (const image of root.querySelectorAll('[data-signature]')) {
            const response = await SistemaDocsUI.fetch(`${api}/api/firmantes/firmas/${image.dataset.signature}/imagen`, {credentials:'include'});
            if (response.ok) { const url=URL.createObjectURL(await response.blob()); imageUrls.push(url); image.src=url; }
            else image.alt='Recurso no disponible';
        }
    };
    const detail = async id => {
        $('signerDetail').hidden = true;
        $('signatureForm').reset();
        selected = id;
        const s = await request(`/api/firmantes/${id}`);
        $('signerDetailTitle').textContent = s.nombreCompleto;
        $('signerDetailText').textContent = `${s.cargo} · ${s.institucion} · nombramiento ${s.id}. ${s.activo ? 'Activo' : 'Inactivo'}.`;
        const history = await request(`/api/firmantes/${id}/historial`);
        $('signerHistory').innerHTML = `<table class="table"><thead><tr><th>Versión personal</th><th>Nombre / cargo</th><th>Vigencia</th><th>Imágenes históricas</th></tr></thead><tbody>${history.map(h=>`<tr><td>v${h.personaVersion}</td><td>${esc(h.nombreCompleto)}<br>${esc(h.cargo)}</td><td>${esc(h.inicio)} a ${esc(h.fin || 'abierta')}</td><td>${h.firmas.map(f=>`v${f.numero}${f.tieneSello?' + sello':''} (${esc(f.creadoEn.slice(0,10))})`).join('<br>') || 'Sin firma'}</td></tr>`).join('')}</tbody></table>`;
        $('replacementSigner').innerHTML='<option value="">Selecciona nuevo nombramiento</option>'+signers.filter(x=>x.id!==id && x.activo).map(x=>`<option value="${x.id}">${esc(x.nombreCompleto)} · ${esc(x.cargo)} · ${esc(x.inicio)}</option>`).join('');
        $('signerDetail').hidden = false;
    };
    const edit = s => {
        editing = s?.id || null; $('signerForm').reset(); $('signerFormError').textContent='';
        $('signerModalTitle').textContent=editing?'Nueva versión del firmante':'Nuevo firmante';
        for (const [id,key] of Object.entries({signerTitle:'tratamiento',signerName:'nombre',signerLastName:'apellidoPaterno',signerSecondName:'apellidoMaterno',signerInstitution:'institucionVersionId',signerPosition:'cargo',signerStart:'inicio',signerEnd:'fin'})) $(id).value=s?.[key] || '';
        if (!s) $('signerStart').value=new Date().toISOString().slice(0,10);
        bootstrap.Modal.getOrCreateInstance($('signerModal')).show();
    };
    $('newSigner').addEventListener('click',()=>edit(null));
    $('signerRows').addEventListener('click',e=>{const b=e.target.closest('button'); if(!b)return; run(async()=>{
        if(b.dataset.view) await detail(Number(b.dataset.view));
        if(b.dataset.edit) edit(signers.find(x=>x.id===Number(b.dataset.edit)));
        if(b.dataset.state) {const s=signers.find(x=>x.id===Number(b.dataset.state)); if(!confirm(`${s.activo?'Desactivar':'Activar'} a ${s.nombreCompleto}? No cambia documentos emitidos.`))return;
            await request(`/api/firmantes/${s.id}/estado`,'PUT',{activo:!s.activo}); await load(); if(selected===s.id)await detail(s.id); notice('Estado actualizado; historial conservado.');}
    }); });
    $('signerForm').addEventListener('submit',e=>{e.preventDefault();run(async()=>{
        const dto={nombre:$('signerName').value,apellidoPaterno:$('signerLastName').value,apellidoMaterno:$('signerSecondName').value,tratamiento:$('signerTitle').value,
            institucionVersionId:Number($('signerInstitution').value),cargo:$('signerPosition').value,inicio:$('signerStart').value,fin:$('signerEnd').value || null};
        const s=await request(editing?`/api/firmantes/${editing}/versiones`:'/api/firmantes','POST',dto);
        bootstrap.Modal.getInstance($('signerModal')).hide(); await load(); await detail(s.id); notice('Nombramiento guardado. Carga su firma visual para utilizarlo.');
    });});
    $('signatureForm').addEventListener('submit',e=>{e.preventDefault();run(async()=>{
        const body=new FormData();body.append('archivo',$('signatureFile').files[0]);if($('sealFile').files[0])body.append('sello',$('sealFile').files[0]);
        await request(`/api/firmantes/${selected}/firmas`,'POST',body);await load();await detail(selected);notice('Nueva versión de firma guardada; las anteriores permanecen intactas.');
    });});
    $('replaceSignerForm').addEventListener('submit',e=>{e.preventDefault();run(async()=>{
        if(!confirm('Cerrar la vigencia anterior y registrar el reemplazo? Las publicaciones no se reasignan automáticamente.'))return;
        await request(`/api/firmantes/${selected}/reemplazar`,'POST',{nuevoFirmanteId:Number($('replacementSigner').value),fecha:$('replacementDate').value});
        await load();await detail(selected);notice('Reemplazo registrado. Publica una nueva versión de plantilla con el nuevo firmante.');
    });});
    $('newSigner').disabled = true;
    run(async()=>{
        try {
            const institutions=await request('/api/catalogos/instituciones-versiones');
            $('signerInstitution').innerHTML=institutions.map(x=>`<option value="${x.id}">${esc(x.nombre)}</option>`).join('');
            await load(); $('newSigner').disabled = false;
        } catch (error) {
            $('signerRows').innerHTML='<tr><td colspan="6">No se pudo consultar el catálogo de firmantes. Recarga la página para reintentar.</td></tr>';
            throw error;
        }
    });
})();
