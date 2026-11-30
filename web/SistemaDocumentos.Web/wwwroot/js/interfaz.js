// Presentación compartida: no cambia contratos, permisos ni contenido documental.
window.SistemaDocsUI = (() => {
    'use strict';
    const escape = value => String(value ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
    const message = value => {
        const text = String(value?.message ?? value ?? '');
        return /failed to fetch|networkerror|network request failed|load failed/i.test(text)
            ? 'No pudimos conectar con el servidor. Revisa la conexión e intenta nuevamente.' : text;
    };
    const request = async (...args) => {
        try { return await fetch(...args); }
        catch (error) {
            // Mantener cancelaciones deliberadas y errores de programación sin ocultarlos.
            if (error.name === 'TypeError' && /fetch|network|load failed/i.test(error.message))
                throw new Error(message(error), { cause: error });
            throw error;
        }
    };
    const stateClass = value => {
        if (['Vigente', 'Activo', 'Exitoso', 'Generada', 'Completado', 'Valido', 'Correcto'].includes(value)) return 'status-active';
        if (['Vencido', 'Fuera de vigencia'].includes(value)) return 'status-expired';
        if (['Pausado', 'Pendiente', 'Preparado', 'Borrador', 'CompletadoConErrores'].includes(value)) return 'status-warning';
        if (['Cancelado', 'Cancelada', 'Revocado', 'Fallido', 'Fallida', 'Error', 'Invalido'].includes(value)) return 'status-cancelled';
        if (value === 'Procesando') return 'status-processing';
        return 'status-inactive';
    };
    const badge = value => `<span class="status-badge ${stateClass(value)}">${escape(value)}</span>`;
    return { escape, message, fetch: request, stateClass, badge };
})();
