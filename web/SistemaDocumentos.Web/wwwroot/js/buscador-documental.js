(() => {
    'use strict';
    const root = document.getElementById('searchApp'); if (!root) return;
    const { escape: e, date, get, notice, state } = window.DocumentQueries;
    const form = document.getElementById('searchFilters'), rows = document.getElementById('searchRows');
    let page = 1, controller;
    const initial = new URLSearchParams(location.search);
    const requestedPage = Number(initial.get('pagina') || 1); page = Number.isInteger(requestedPage) && requestedPage > 0 && requestedPage <= 100000 ? requestedPage : 1;
    let extra = new URLSearchParams([...initial].filter(([key]) => ['tipoId', 'firmanteId', 'institucionId', 'cursoExacto', 'eventoExacto'].includes(key)));
    for (const [key, value] of initial) { const input = form.elements.namedItem(key); if (input) { if (input.type === 'checkbox') input.checked = value === 'true'; else input.value = value; } }
    const load = async () => {
        controller?.abort(); controller = new AbortController(); const active = controller;
        root.setAttribute('aria-busy', 'true'); rows.replaceChildren(); notice('searchNotice', '');
        document.getElementById('searchPage').textContent = 'Consultando…';
        document.getElementById('searchPrevious').disabled = document.getElementById('searchNext').disabled = true;
        const params = new URLSearchParams(extra);
        for (const [key, value] of new FormData(form)) if (String(value).trim()) params.set(key, String(value).trim());
        params.set('pagina', String(page));
        try {
            const r = await get(root, '/api/documentos/buscar?' + params, active.signal);
            if (active !== controller) return;
            rows.innerHTML = r.elementos.map(x => `<tr><td>${e(x.folio)}</td><td>${e(x.nombre || 'Sin dato de persona')}</td><td>${e(x.tipo)}</td><td>${e(x.institucion)}</td><td>${date(x.fechaUtc)}</td><td>${x.firmantes.map(f => `${e(f.nombre)}<small class="d-block text-muted">${e(f.cargo)}</small>`).join('<br>') || '—'}</td><td class="query-lot">${e(x.lote || 'Individual')}</td><td>${state(x.estado)}</td><td><div class="d-flex flex-wrap gap-1"><a class="btn btn-light btn-sm" href="/Documentos?documento=${x.id}">Detalle / historial</a><a class="btn btn-light btn-sm" target="_blank" rel="noopener" href="${e(root.dataset.apiBaseUrl.replace(/\/$/, ''))}/api/documentos/${x.id}/pdf">PDF oficial</a><details class="export-menu"><summary class="btn btn-light btn-sm">Imagen derivada</summary><div class="export-menu-links"><a target="_blank" rel="noopener" href="${e(root.dataset.apiBaseUrl.replace(/\/$/, ''))}/api/documentos/${x.id}/png">PNG · 150 DPI</a><a target="_blank" rel="noopener" href="${e(root.dataset.apiBaseUrl.replace(/\/$/, ''))}/api/documentos/${x.id}/jpg">JPG · 150 DPI</a></div></details><a class="btn btn-light btn-sm" target="_blank" rel="noopener" href="${e(root.dataset.apiBaseUrl.replace(/\/$/, ''))}/api/documentos/${x.id}/validacion">Validar</a></div></td></tr>`).join('') || '<tr><td colspan="9" class="document-empty-state">No hay documentos con estos filtros.</td></tr>';
            document.getElementById('searchPage').textContent = `${r.total} resultados · Página ${r.pagina} de ${Math.max(1, Math.ceil(r.total / r.tamano))}`;
            document.getElementById('searchPrevious').disabled = page <= 1;
            document.getElementById('searchNext').disabled = page * r.tamano >= r.total;
            history.replaceState(null, '', '/Documentos/Buscar?' + params);
        } catch (error) { if (error.name !== 'AbortError') { notice('searchNotice', error.message); document.getElementById('searchPage').textContent = 'Consulta no disponible'; } }
        finally { if (active === controller) root.setAttribute('aria-busy', 'false'); }
    };
    form.addEventListener('submit', event => { event.preventDefault(); page = 1; load(); });
    document.getElementById('searchClear').addEventListener('click', () => { form.reset(); extra = new URLSearchParams(); page = 1; load(); });
    document.getElementById('searchPrevious').addEventListener('click', () => { page--; load(); });
    document.getElementById('searchNext').addEventListener('click', () => { page++; load(); });
    load();
})();
