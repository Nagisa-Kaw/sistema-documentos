// Consultas de solo lectura; nunca transporta PDF ni JSON de diseño.
window.DocumentQueries = (() => {
    'use strict';
    const escape = value => String(value ?? '').replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;').replaceAll("'", '&#039;');
    const date = value => {
        if (!value) return '—';
        const parsed = new Date(value.endsWith('Z') ? value : value + 'Z');
        return `${escape(parsed.toLocaleString('es-MX'))}<small class="d-block text-muted">${escape(parsed.toISOString().slice(0, 16).replace('T', ' '))} UTC</small>`;
    };
    const get = async (root, route, signal) => {
        const r = await fetch(root.dataset.apiBaseUrl.replace(/\/$/, '') + route, { credentials: 'include', signal, cache: 'no-store' });
        if (!r.ok) { const p = await r.json().catch(() => ({})); throw Error(p.detail || p.title || `No se pudo consultar la API (${r.status}).`); }
        return r.json();
    };
    const notice = (id, value) => { const el = document.getElementById(id); el.textContent = value || ''; el.hidden = !value; };
    const state = value => `<span class="status-badge ${value === 'Vigente' ? 'status-active' : value === 'Vencido' ? 'status-expired' : 'status-cancelled'}">${escape(value)}</span>`;
    return { escape, date, get, notice, state };
})();
