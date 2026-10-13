(() => {
    "use strict";

    const root = document.getElementById("documentosApp");
    if (!root) return;

    const apiBase = root.dataset.apiBaseUrl.replace(/\/$/, "");
    const byId = (id) => document.getElementById(id);
    const form = byId("newDocumentForm");
    const publicationSelect = byId("publicationSelect");
    const fields = byId("documentVariableFields");
    const status = byId("generationStatus");
    const notice = byId("documentsNotice");
    const tableBody = byId("documentsTableBody");
    const generateButton = byId("generateDocumentButton");
    // No permitir cambiar de operación mientras su PDF/confirmación sigue en curso.
    byId('nuevoDocumentoModal').addEventListener('hide.bs.modal', event => {
        if (generateButton.disabled) event.preventDefault();
    });
    let publications = [];
    let documents = [];
    let reissue = null;
    let documentBase = null;
    const canIssue = root.dataset.canIssue === 'true';
    let reasons = [];
    let stateAction = null;
    const canManageStatus = root.dataset.manageStatus === "true";

    const escapeHtml = (value) => String(value ?? "")
        .replaceAll("&", "&amp;").replaceAll("<", "&lt;").replaceAll(">", "&gt;")
        .replaceAll('"', "&quot;").replaceAll("'", "&#039;");

    const formatDate = (value) => value
        ? new Intl.DateTimeFormat("es-MX", { dateStyle: "medium" }).format(new Date(value))
        : "No aplica";

    const request = async (path, options = {}) => {
        const { headers: extraHeaders, ...requestOptions } = options;
        const method = (options.method || "GET").toUpperCase();
        const response = await SistemaDocsUI.fetch(`${apiBase}${path}`, {
            credentials: "include",
            headers: {
                ...(options.body ? { "Content-Type": "application/json" } : {}),
                ...(method !== "GET" ? { "X-SistemaDocs-Request": "1" } : {}),
                ...(extraHeaders || {})
            },
            ...requestOptions
        });
        if (!response.ok) {
            let message = `La API respondió con estado ${response.status}.`;
            try {
                const problem = await response.json();
                message = problem.detail || problem.title || message;
            } catch { }
            throw new Error(message);
        }
        return response.status === 204 ? null : response.json();
    };

    const showStatus = (message, type = "info") => {
        status.hidden = false;
        status.className = `document-generation-status document-generation-${type}`;
        status.textContent = message;
    };

    const showNotice = (message, type = "info") => {
        notice.hidden = !message;
        notice.className = `document-notice document-notice-${type}`;
        notice.textContent = message || "";
    };

    const renderDocuments = () => {
        const search = byId("documentSearch").value.trim().toLocaleLowerCase("es");
        const state = byId("documentState").value;
        const filtered = documents.filter((document) =>
            (!state || document.estado === state) &&
            (!search || [document.folio, document.propietario, document.tipoDocumento, document.plantilla]
                .some((value) => String(value || "").toLocaleLowerCase("es").includes(search))));

        if (!filtered.length) {
            tableBody.innerHTML = `<tr><td colspan="7" class="document-empty-state">${documents.length ? "No hay resultados con estos filtros." : "Todavía no se han generado documentos."}</td></tr>`;
            return;
        }

        tableBody.innerHTML = filtered.map((document) => {
            const statusClass = document.estado === "Vencido" ? "status-expired" : ["Cancelado", "Revocado"].includes(document.estado) ? "status-cancelled" : "status-active";
            const actions = `<button class="btn btn-light btn-sm" type="button" data-history="${document.id}">Ver / Historial</button>` +
                (canManageStatus ? `${document.estado === "Vigente" ? `<button class="btn btn-outline-danger btn-sm" type="button" data-state="cancelar" data-document="${document.id}">Cancelar</button><button class="btn btn-outline-danger btn-sm" type="button" data-state="revocar" data-document="${document.id}">Revocar</button>` : ""}<button class="btn btn-outline-primary btn-sm" type="button" data-reissue="${document.id}">Reemitir</button>` : "");
            return `<tr>
                <td><strong>${escapeHtml(document.folio)}</strong><small class="document-template-version">${escapeHtml(document.plantilla)} · v${escapeHtml(document.versionPlantilla)}</small></td>
                <td>${escapeHtml(document.tipoDocumento)}</td>
                <td>${escapeHtml(document.propietario)}</td>
                <td>${escapeHtml(formatDate(document.emitidoEn))}</td>
                <td>${escapeHtml(formatDate(document.venceEl))}</td>
                <td><span class="status-badge ${statusClass}">${escapeHtml(document.estado)}</span></td>
                <td class="text-end"><div class="d-flex flex-wrap gap-1 justify-content-end"><button class="action-button" type="button" data-open-pdf="${document.id}" title="Abrir PDF" aria-label="Abrir PDF ${escapeHtml(document.folio)}"><i class="fa-regular fa-file-pdf"></i></button>${actions}</div></td>
            </tr>`;
        }).join("");
    };

    const loadDocuments = async () => {
        try {
            documents = await request("/api/documentos");
            const selectedId = new URLSearchParams(location.search).get("documento");
            const selected = selectedId && documents.find(item => String(item.id) === selectedId);
            if (selected) byId("documentSearch").value = selected.folio;
            renderDocuments();
            showNotice("");
            if (selectedId) await showHistory(Number(selectedId));
        } catch (error) {
            documents = [];
            renderDocuments();
            showNotice(`No se pudo consultar la API: ${error.message}`, "error");
        }
    };

    const inputType = (type) => ({ Numero: "number", Fecha: "date", Booleano: "checkbox" }[type] || "text");

    const renderVariableFields = () => {
        const publication = publications.find((item) => String(item.id) === publicationSelect.value);
        if (!publication) {
            fields.innerHTML = '<div class="col-12 document-variable-placeholder">Selecciona una plantilla para ver sus campos.</div>';
            byId("publicationHelp").textContent = "Selecciona la plantilla que se utilizará para esta emisión.";
            return;
        }

        byId("publicationHelp").textContent = `${publication.tipoDocumento} · Versión ${publication.version} · ${publication.anchoPt} × ${publication.altoPt} pt`;
        const variables = publication.variables.filter((variable) => !variable.automatica);
        if (!variables.length) {
            fields.innerHTML = '<div class="col-12 document-variable-placeholder">Esta plantilla solo contiene valores automáticos.</div>';
            return;
        }

        fields.innerHTML = variables.map((variable) => {
            const type = inputType(variable.tipo);
            const required = variable.obligatoria ? "required" : "";
            const marker = variable.obligatoria ? " *" : "";
            const defaultValue = variable.valorPredeterminado || "";
            if (type === "checkbox") {
                return `<div class="col-md-6"><div class="form-check document-boolean-field">
                    <input class="form-check-input" type="checkbox" id="variable-${variable.id}" data-variable-key="${escapeHtml(variable.clave)}" ${defaultValue.toLowerCase() === "true" ? "checked" : ""}>
                    <label class="form-check-label" for="variable-${variable.id}">${escapeHtml(variable.clave)}${marker}</label>
                    ${variable.descripcion ? `<div class="form-text">${escapeHtml(variable.descripcion)}</div>` : ""}
                </div></div>`;
            }
            return `<div class="col-md-6">
                <label class="form-label" for="variable-${variable.id}">${escapeHtml(variable.clave)}${marker}</label>
                <input class="form-control" id="variable-${variable.id}" data-variable-key="${escapeHtml(variable.clave)}" type="${type}" value="${escapeHtml(defaultValue)}" ${type === "number" ? 'step="any"' : ""} ${required}>
                ${variable.descripcion ? `<div class="form-text">${escapeHtml(variable.descripcion)}</div>` : ""}
            </div>`;
        }).join("");
        if (reissue) {
            for (const input of fields.querySelectorAll('[data-variable-key]')) {
                const previous = reissue.source.documento.datos.find(x => x.clave === input.dataset.variableKey);
                if (previous) { if (input.type === 'checkbox') input.checked = previous.valor === 'true'; else input.value = previous.valor ?? ''; }
            }
        }
        if (documentBase) fields.querySelectorAll('[data-variable-key]').forEach(input => {
            const value = documentBase.valores[input.dataset.variableKey];
            if (value == null) return;
            if (input.type === 'checkbox') input.checked = value.toLowerCase() === 'true'; else input.value = value;
        });
    };

    const loadPublications = async () => {
        try {
            publications = await request("/api/documentos/publicaciones");
            publicationSelect.innerHTML = '<option value="">Selecciona una publicación</option>' + publications.map((publication) =>
                `<option value="${publication.id}">${escapeHtml(publication.plantilla)} · v${publication.version} · ${escapeHtml(publication.tipoDocumento)}</option>`).join("");
            if (!publications.length) publicationSelect.innerHTML = '<option value="">No hay plantillas publicadas activas</option>';
        } catch (error) {
            publicationSelect.innerHTML = '<option value="">No fue posible cargar publicaciones</option>';
            showNotice(`No se pudo consultar la API: ${error.message}`, "error");
        }
        renderVariableFields();
    };


    const collectValues = () => {
        const values = {};
        fields.querySelectorAll("[data-variable-key]").forEach((input) => {
            values[input.dataset.variableKey] = input.type === "checkbox" ? input.checked : input.value;
        });
        return values;
    };

    form.addEventListener("submit", async (event) => {
        event.preventDefault();
        if (generateButton.disabled) return;
        if (reissue?.pending) { await resumeReissue(); return; }
        if (!form.reportValidity()) return;
        if (!publicationSelect.value) {
            showStatus("Selecciona una plantilla publicada.", "error");
            return;
        }

        generateButton.disabled = true;
        status.hidden = true;
        try {
            if (reissue) {
                if (!byId('reissueConfirmed').checked) throw new Error('Confirma explícitamente la nueva emisión.');
                if (!byId('reissueReason').value || (byId('reissueReason').value === 'Otro' && !byId('reissueObservation').value.trim()))
                    throw new Error('Selecciona motivo. Otro requiere una descripción.');
                const expires = byId('documentExpiresAt').value;
                reissue.pending = crypto.randomUUID();
                sessionStorage.setItem(reissue.storageKey, reissue.pending);
                const prepared = await request(`/api/documentos/${reissue.id}/reemision/preparar`, { method: 'POST', body: JSON.stringify({
                    idempotencia: reissue.pending, publicacionPlantillaId: Number(publicationSelect.value), valores: collectValues(),
                    venceEl: expires ? `${expires}T23:59:59Z` : null, cancelarOriginal: byId('reissueCancelOriginal').checked,
                    motivo: byId('reissueReason').value, observacion: byId('reissueObservation').value, confirmado: true
                }) });
                await finishReissue(prepared); return;
            }
            showStatus("Validando datos y preparando folio...", "info");
            const expires = byId("documentExpiresAt").value;
            const prepared = await request("/api/documentos/preparar", {
                method: "POST",
                body: JSON.stringify({
                    publicacionPlantillaId: Number(publicationSelect.value),
                    valores: collectValues(),
                    venceEl: expires ? `${expires}T23:59:59` : null
                })
            });
            showStatus(`El servidor está generando el PDF oficial de ${prepared.folio}...`, "info");
            const document = await request("/api/documentos/generar", {
                method: "POST",
                body: JSON.stringify({ preparacionId: prepared.preparacionId })
            });
            await loadDocuments();
            showStatus(`Documento ${document.folio} generado correctamente.`, "success");
            form.reset();
            publicationSelect.value = "";
            renderVariableFields();
            setTimeout(() => bootstrap.Modal.getInstance(byId("nuevoDocumentoModal"))?.hide(), 900);
        } catch (error) {
            showStatus(error.message || "No fue posible generar el documento.", "error");
        } finally {
            generateButton.disabled = false;
            setReissuePending();
        }
    });

    const reasonOptions = () => '<option value="">Selecciona motivo</option>' + reasons.map(x => `<option value="${escapeHtml(x.codigo)}">${escapeHtml(x.nombre)}</option>`).join('');
    const ensureReasons = async () => { if (!reasons.length) reasons = await request('/api/documentos/motivos'); };
    const setReissuePending = () => {
        const pending = Boolean(reissue?.pending);
        byId('resumeReissue').hidden = !pending;
        byId('restartReissue').hidden = !pending;
        generateButton.hidden = pending;
        form.querySelectorAll('input,select,textarea').forEach(x => x.disabled = pending);
        if (reissue && !pending) byId('reissueCancelOriginal').disabled = reissue.source.documento.estado !== 'Vigente';
    };
    const resetReissue = () => {
        documentBase = null;
        reissue = null; byId('reissueOptions').hidden = true;
        byId('nuevoDocumentoModalLabel').textContent = 'Generar documento';
        setReissuePending();
    };
    const finishReissue = async result => {
        let document;
        if (result.documentoId) document = await request(`/api/documentos/${result.documentoId}`);
        else {
            showStatus(`El servidor está generando la nueva emisión ${result.preparado.folio}...`);
            document = await request(`/api/documentos/${reissue.id}/reemision/confirmar`, { method: 'POST', body: JSON.stringify({
                idempotencia: result.idempotencia, preparacionId: result.preparado.preparacionId
            }) });
        }
        sessionStorage.removeItem(reissue.storageKey);
        await loadDocuments();
        generateButton.disabled = false;
        bootstrap.Modal.getInstance(byId('nuevoDocumentoModal'))?.hide();
        resetReissue();
        showNotice(`Reemisión confirmada: ${document.folio}. El PDF anterior permanece intacto.`, 'success');
    };
    const resumeReissue = async () => {
        if (!reissue?.pending || generateButton.disabled) return;
        generateButton.disabled = true; byId('resumeReissue').disabled = true; byId('restartReissue').disabled = true;
        try {
            const prepared = await request(`/api/documentos/${reissue.id}/reemision/${reissue.pending}`);
            await finishReissue(prepared);
        } catch (error) { showStatus(error.message + ' Si la preparación expiró o no llegó a registrarse, descártala para corregir los datos.', 'error'); }
        finally { generateButton.disabled = false; byId('resumeReissue').disabled = false; byId('restartReissue').disabled = false; setReissuePending(); }
    };
    byId('resumeReissue').addEventListener('click', resumeReissue);
    byId('restartReissue').addEventListener('click', () => {
        if (!reissue || !confirm('La preparación no modifica el original. ¿Descartarla de esta pestaña? Si ya fue confirmada, el servidor impedirá crear un segundo sucesor.')) return;
        sessionStorage.removeItem(reissue.storageKey); reissue.pending = null; setReissuePending();
    });
    byId('openDocumentModal').addEventListener('click', () => { resetReissue(); form.reset(); renderVariableFields(); status.hidden = true; });

    const startReissue = async id => {
        await ensureReasons();
        const source = await request(`/api/documentos/${id}/reemision/datos`);
        if (source.documentoSucesorId && !sessionStorage.getItem(`sistemadocs.reemision.${id}`)) {
            showNotice('Este documento ya tiene un sucesor. Consulta el Historial y continúa desde el folio más reciente.', 'info');
            return;
        }
        reissue = { id, source, storageKey: `sistemadocs.reemision.${id}`, pending: sessionStorage.getItem(`sistemadocs.reemision.${id}`) };
        form.reset(); status.hidden = true;
        byId('reissueOptions').hidden = false;
        byId('nuevoDocumentoModalLabel').textContent = 'Reemitir documento';
        byId('reissueSource').textContent = `${source.documento.folio} · ${source.documento.propietario} · ${source.documento.estado}`;
        byId('reissueReason').innerHTML = reasonOptions();
        publicationSelect.value = publications.some(x => x.id === source.publicacionPlantillaId) ? String(source.publicacionPlantillaId) : '';
        byId('documentExpiresAt').value = source.documento.venceEl?.slice(0,10) || '';
        renderVariableFields(); setReissuePending();
        bootstrap.Modal.getOrCreateInstance(byId('nuevoDocumentoModal')).show();
    };
    const showHistory = async id => {
        const h = await request(`/api/documentos/${id}/historial`), d = h.documento;
        byId('documentHistoryTitle').textContent = `${d.folio} · ${d.estado}`;
        byId('documentHistoryContent').innerHTML = `<p>${escapeHtml(d.propietario)} · ${escapeHtml(d.tipoDocumento)} · ${escapeHtml(d.plantilla)} v${d.versionPlantilla}</p>
            <div class="document-export-actions"><a class="btn btn-outline-primary" href="${apiBase}/api/documentos/${id}/pdf" target="_blank" rel="noopener">PDF oficial</a><details class="export-menu"><summary class="btn btn-light">Exportar como imagen</summary><div class="export-menu-links"><a href="${apiBase}/api/documentos/${id}/png" target="_blank" rel="noopener">PNG · 150 DPI</a><a href="${apiBase}/api/documentos/${id}/jpg" target="_blank" rel="noopener">JPG · 150 DPI</a></div></details></div><p class="form-text">Las imágenes son derivados del PDF oficial histórico. Si tiene varias páginas se descargan juntas en un ZIP. Su estado actual se consulta mediante validación.</p>
            <p>Validaciones registradas: ${h.totalValidaciones}. Última: ${escapeHtml(formatDate(h.ultimaValidacion))}.</p>
            <ol class="document-history-list">${h.eventos.map(e => `<li class="mb-3"><strong>${escapeHtml(e.tipo)}</strong> · ${escapeHtml(new Date(e.fecha.endsWith('Z') ? e.fecha : e.fecha + 'Z').toLocaleString('es-MX'))}<br>
                ${escapeHtml([e.estadoAnterior && `${e.estadoAnterior} a ${e.estadoNuevo}`, e.motivo, e.detalle, e.usuario].filter(Boolean).join(' · '))}
                ${e.observacion ? `<p class="mb-0 text-muted">${escapeHtml(e.observacion)}</p>` : ''}</li>`).join('')}</ol>
            ${h.relaciones.map(r => `<p><a href="/Documentos?documento=${r.documentoOrigenId}">${escapeHtml(r.folioOrigen)}</a> a <a href="/Documentos?documento=${r.documentoDestinoId}">${escapeHtml(r.folioDestino)}</a> (${escapeHtml(r.tipo)})</p>`).join('')}`;
        if (canIssue) {
            const clone = document.createElement('button'); clone.className = 'btn btn-outline-primary mt-2'; clone.type = 'button';
            clone.textContent = 'Duplicar / Usar como base';
            clone.addEventListener('click', async () => {
                clone.disabled = true;
                try {
                    const source = await request(`/api/documentos/${id}/usar-como-base`, { method: 'POST' });
                    resetReissue(); documentBase = source; form.reset();
                    publicationSelect.value = String(source.publicacionPlantillaId); renderVariableFields();
                    byId('nuevoDocumentoModalLabel').textContent = 'Nueva emisión desde documento base';
                    showStatus(source.aviso); bootstrap.Modal.getInstance(byId('documentHistoryModal')).hide();
                    bootstrap.Modal.getOrCreateInstance(byId('nuevoDocumentoModal')).show();
                } catch (e) { showNotice(e.message, 'error'); }
                finally { clone.disabled = false; }
            });
            byId('documentHistoryContent').append(clone);
        }
        bootstrap.Modal.getOrCreateInstance(byId('documentHistoryModal')).show();
    };
    const showState = async (id, action) => {
        await ensureReasons();
        const d = await request(`/api/documentos/${id}`);
        stateAction = { id, action }; byId('documentStateForm').reset(); byId('documentStateError').textContent = '';
        byId('documentStateTitle').textContent = action === 'cancelar' ? 'Cancelar documento' : 'Revocar documento';
        byId('documentStateSummary').textContent = `${d.folio} · ${d.propietario} · ${d.tipoDocumento} · ${d.estado}`;
        byId('documentStateWarning').textContent = `El documento dejará de ser válido y el QR mostrará ${action === 'cancelar' ? 'Cancelado' : 'Revocado'}. Su PDF e historial permanecerán intactos. Esta acción no se puede revertir.`;
        byId('documentStateReason').innerHTML = reasonOptions();
        bootstrap.Modal.getOrCreateInstance(byId('documentStateModal')).show();
    };
    byId('documentStateForm').addEventListener('submit', async event => {
        event.preventDefault(); const button = byId('confirmDocumentState');
        if (button.disabled || !stateAction) return; button.disabled = true;
        try {
            const result = await request(`/api/documentos/${stateAction.id}/${stateAction.action}`, { method: 'POST', body: JSON.stringify({
                motivo: byId('documentStateReason').value, observacion: byId('documentStateObservation').value, confirmado: byId('documentStateConfirmed').checked
            }) });
            bootstrap.Modal.getInstance(byId('documentStateModal')).hide();
            await loadDocuments(); showNotice(`${result.folio}: ${result.estado}. PDF histórico conservado.`, 'success');
        } catch (error) { byId('documentStateError').textContent = error.message; }
        finally { button.disabled = false; }
    });
    tableBody.addEventListener('click', async event => {
        const button = event.target.closest('[data-history],[data-state],[data-reissue]');
        if (!button || button.disabled) return; button.disabled = true;
        try {
            if (button.dataset.history) await showHistory(Number(button.dataset.history));
            if (canManageStatus && button.dataset.state) await showState(Number(button.dataset.document), button.dataset.state);
            if (canManageStatus && button.dataset.reissue) await startReissue(Number(button.dataset.reissue));
        } catch (error) { showNotice(error.message, 'error'); }
        finally { button.disabled = false; }
    });

    publicationSelect.addEventListener("change", renderVariableFields);
    byId("documentSearch").addEventListener("input", renderDocuments);
    byId("documentState").addEventListener("change", renderDocuments);
    tableBody.addEventListener("click", (event) => {
        const button = event.target.closest("[data-open-pdf]");
        if (button) window.open(`${apiBase}/api/documentos/${button.dataset.openPdf}/pdf`, "_blank", "noopener");
    });

    Promise.all([loadPublications(), loadDocuments()]);
})();
