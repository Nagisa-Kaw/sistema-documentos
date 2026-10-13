(() => {
    'use strict';
    const root = document.getElementById('bulkSignersApp'); if (!root) return;
    const $ = id => document.getElementById(id), api = root.dataset.apiBaseUrl.replace(/\/$/, '');
    const esc = v => String(v ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
    let rows = [], next = null, operation = null, busy = false, committedRequest = null, previewBinding = null;
    const notice = (text, error = false) => { $('bulkSignerNotice').hidden = false; $('bulkSignerNotice').textContent = text; $('bulkSignerNotice').className = `document-notice document-notice-${error ? 'error' : 'info'}`; };
    const request = async (url, body) => {
        const response = await SistemaDocsUI.fetch(api + url, { credentials: 'include', ...(body ? { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-SistemaDocs-Request': '1' }, body: JSON.stringify(body) } : {}) });
        const value = await response.json(); if (!response.ok) throw new Error(value.detail || value.title || `HTTP ${response.status}`); return value;
    };
    const setBusy = value => { busy = value; root.querySelectorAll('button,input,select,textarea').forEach(b => b.disabled = value); };
    const fill = (id, values, value, label, all = false) => { $(id).replaceChildren(new Option(all ? 'Todas' : 'Selecciona…', '')); values.forEach(v => $(id).add(new Option(label(v), String(value(v))))); };
    const preview = async cursor => {
        if (busy) return; setBusy(true);
        try {
            const binding = { firmanteAnteriorId: Number($('bulkOldSigner').value), firmaNuevaId: Number($('bulkNewSignature').value),
                institucionId: Number($('bulkInstitution').value) || null, tipoDocumentoId: Number($('bulkType').value) || null,
                nombre: $('bulkName').value.trim() || null, publicacionActiva: $('bulkActive').value === '' ? null : $('bulkActive').value === 'true', despuesDeId: cursor || 0 };
            const result = await request('/api/firmantes/cambio-masivo/preview', binding); previewBinding = binding;
            rows = result.elementos; next = result.siguienteId; operation = crypto.randomUUID(); committedRequest = null;
            $('bulkNext').hidden = !next; $('bulkSignerImpact').hidden = !rows.length; $('bulkSignerResults').replaceChildren(); $('bulkSignerConfirm').reset();
            $('bulkSignerCount').textContent = `${rows.length} configuraciones compatibles en esta página. Selecciona las que deseas actualizar.`;
            $('bulkSignerRows').innerHTML = rows.map((r,i) => `<tr><td><input class="form-check-input" type="checkbox" data-bulk-row="${i}" checked aria-label="Seleccionar ${esc(r.plantilla)}"></td><td>${esc(r.plantilla)} · v${r.objetivo.versionEsperada}</td><td>${esc(r.institucion)}<br>${esc(r.tipoDocumento)}</td><td>${esc(r.anterior)}</td><td>${esc(r.nuevo)}<br>${r.marcadores} espacios</td></tr>`).join('');
            notice(next ? 'Hay más plantillas por revisar. Cada página se confirma por separado.' : 'Impacto calculado. Ningún diseño fue modificado.');
        } catch (e) { rows = []; previewBinding = null; $('bulkSignerImpact').hidden = true; notice(e.message, true); } finally { setBusy(false); }
    };
    $('bulkSignerFilter').addEventListener('submit', e => { e.preventDefault(); preview(0); });
    $('bulkNext').addEventListener('click', () => preview(next));
    $('bulkSignerFilter').addEventListener('input', () => { if (busy) return; rows = []; next = null; $('bulkNext').hidden = true; $('bulkSignerImpact').hidden = true; });
    $('bulkSignerConfirm').addEventListener('submit', async e => {
        e.preventDefault(); if (busy || !rows.length || !previewBinding) return;
        const targets = [...root.querySelectorAll('[data-bulk-row]:checked')].map(x => rows[Number(x.dataset.bulkRow)].objetivo);
        if (!targets.length || targets.length !== Number($('bulkConfirmCount').value)) return notice('La cantidad escrita debe coincidir exactamente con la selección.', true);
        if (committedRequest) return notice('Esta confirmación ya se envió. Revisa el resultado o recalcula el impacto antes de otra operación.');
        const body = { operacionId: operation, firmanteAnteriorId: previewBinding.firmanteAnteriorId, firmaNuevaId: previewBinding.firmaNuevaId,
            motivo: $('bulkReason').value.trim(), confirmado: $('bulkConfirmed').checked, cantidadConfirmada: targets.length, objetivos: targets };
        setBusy(true);
        try {
            const result = await request('/api/firmantes/cambio-masivo', body); committedRequest = body;
            $('bulkSignerResults').innerHTML = `<h4>Resultados</h4><ul>${result.map(r => `<li>${esc(rows.find(x => x.objetivo.plantillaId === r.plantillaId)?.plantilla)}: ${esc(r.estado)} · ${esc(r.mensaje)} ${r.nuevaVersion ? `<a href="/Plantillas?plantilla=${r.plantillaId}&version=${r.nuevaVersion}">Revisar v${r.nuevaVersion}</a>` : ''}</li>`).join('')}</ul>`;
            notice('Operación terminada. Los borradores no están publicados y los documentos históricos permanecen intactos.');
        } catch (err) { notice(err.message + ' Puedes reintentar la misma selección: conserva su identificador de operación.', true); }
        finally { setBusy(false); }
    });
    Promise.all([request('/api/firmantes'), request('/api/firmantes/opciones'), request('/api/catalogos/instituciones-versiones'), request('/api/catalogos/tipos-documento')])
        .then(([old, options, institutions, types]) => {
            fill('bulkOldSigner', old, x => x.id, x => `${x.nombreCompleto} · ${x.cargo}${x.vigente ? '' : ' · histórico/inactivo'}`);
            fill('bulkNewSignature', options, x => x.firmaId, x => `${x.nombre} · ${x.cargo} · firma v${x.firmaVersion}`);
            fill('bulkInstitution', [...new Map(institutions.map(x => [x.institucionId,x])).values()], x => x.institucionId, x => x.nombre, true);
            fill('bulkType', types, x => x.id, x => x.nombre, true);
        }).catch(e => notice(e.message, true));
})();
