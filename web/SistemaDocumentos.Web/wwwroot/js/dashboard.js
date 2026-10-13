(() => {
    'use strict';
    const root = document.getElementById('dashboardApp'); if (!root) return;
    const { escape: e, date, get, notice, state } = window.DocumentQueries;
    const form = document.getElementById('dashboardFilters'); let controller, period = new URLSearchParams();
    const chart = (key, groups) => {
        const max = Math.max(1, ...groups.map(x => x.total));
        const filter = { porTipo: 'tipoId', porAnio: 'anio', porFirmante: 'firmanteId', porCurso: 'curso', porEvento: 'evento' }[key];
        document.getElementById('chart-' + key).innerHTML = groups.map(x => {
            const link = new URLSearchParams(period); link.set(filter, x.clave ?? '');
            if (key === 'porCurso' || key === 'porEvento') link.set(filter + 'Exacto', 'true');
            return `<div class="query-bar-row"><div class="query-bar-label">${x.clave == null ? e(x.etiqueta) : `<a href="/Documentos/Buscar?${e(link.toString())}">${e(x.etiqueta)}</a>`}<strong>${x.total.toLocaleString('es-MX')}</strong></div><div class="query-bar-track"><span style="width:${Math.max(1, x.total / max * 100)}%"></span></div></div>`;
        }).join('') || '<p class="query-empty">Sin datos en este periodo.</p>';
    };
    const load = async () => {
        controller?.abort(); controller = new AbortController(); const active = controller;
        const p = new URLSearchParams();
        if (form.periodo.value === 'anio') p.set('anio', String(new Date().getUTCFullYear()));
        if (form.periodo.value === 'rango') for (const k of ['desde', 'hasta']) if (form[k].value) p.set(k, form[k].value);
        root.setAttribute('aria-busy', 'true'); notice('dashboardNotice', '');
        for (const id of ['dashboardCards', 'dashboardDocuments', 'dashboardActivity']) document.getElementById(id).replaceChildren();
        for (const key of ['porTipo', 'porAnio', 'porFirmante', 'porCurso', 'porEvento']) document.getElementById('chart-' + key).replaceChildren();
        document.getElementById('dashboardUpdated').textContent = 'Consultando API…';
        try {
            const r = await get(root, '/api/estadisticas/dashboard?' + p, active.signal); if (active !== controller) return;
            period = p;
            const cards = [['Generados', r.generados], ['Constancias', r.constancias], ['Vigentes', r.vigentes], ['Revocados', r.revocados], ['Cancelados', r.cancelados], ['Vencidos', r.vencidos], ['Documentos validados por QR', r.documentosValidadosQr]];
            document.getElementById('dashboardCards').innerHTML = cards.map(([name, total]) => `<div class="stat-card"><div class="stat-card-title">${e(name)}</div><div class="stat-card-value">${total.toLocaleString('es-MX')}</div></div>`).join('');
            document.getElementById('dashboardUpdated').textContent = `Actualizado: ${new Date(r.calculadoEnUtc).toLocaleString('es-MX')} · QR: ${r.intentosQr} intentos / ${r.validacionesQrExitosas} consultas exitosas / ${r.documentosValidadosQr} documentos únicos.`;
            for (const key of ['porTipo', 'porAnio', 'porFirmante', 'porCurso', 'porEvento']) chart(key, r[key]);
            document.getElementById('dashboardDocuments').innerHTML = r.ultimosDocumentos.map(x => `<tr><td><a href="/Documentos?documento=${x.id}">${e(x.folio)}</a></td><td>${e(x.nombre || 'Sin dato de persona')}</td><td>${e(x.tipo)}<small class="d-block text-muted">${e(x.institucion)}</small></td><td>${date(x.fechaUtc)}</td><td>${state(x.estado)}</td></tr>`).join('') || '<tr><td colspan="5" class="document-empty-state">Sin emisiones en este periodo.</td></tr>';
            document.getElementById('dashboardActivity').innerHTML = r.actividad.map(x => `<div class="dashboard-activity-item"><div><strong>${e(x.accion)}</strong><span>${e(x.modulo)} · ${e(x.resultado)}</span></div><time>${date(x.fechaUtc)}</time></div>`).join('') || '<p class="query-empty">Sin actividad en este periodo.</p>';
        } catch (error) { if (error.name !== 'AbortError') { notice('dashboardNotice', error.message); document.getElementById('dashboardUpdated').textContent = 'Resumen no disponible. Intenta actualizar cuando se restablezca la conexión.'; } }
        finally { if (active === controller) root.setAttribute('aria-busy', 'false'); }
    };
    form.periodo.addEventListener('change', () => { const range = form.periodo.value === 'rango'; form.desde.disabled = form.hasta.disabled = !range; });
    form.addEventListener('submit', event => { event.preventDefault(); load(); }); load();
})();
