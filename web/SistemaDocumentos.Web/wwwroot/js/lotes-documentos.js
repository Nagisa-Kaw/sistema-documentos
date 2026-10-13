(() => {
    "use strict";
    const root = document.getElementById("lotesApp");
    if (!root) return;
    const $ = id => document.getElementById(id);
    const base = root.dataset.apiBaseUrl.replace(/\/$/, "");
    const path = "/api/documentos/lotes";
    const esc = value => String(value ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
    const normalize = value => value.normalize("NFD").replace(/\p{M}/gu, "").replace(/[^\p{L}\p{N}]/gu, "").toUpperCase();
    let publications = [], imported = null, preview = null, activeLot = null;
    let idempotency = null, busy = false, polling = false, resultPage = 1, previewPage = 1;

    async function request(url, method = "GET", body) {
        const form = body instanceof FormData;
        const response = await SistemaDocsUI.fetch(base + url, {
            method, credentials: "include",
            headers: { ...(method !== "GET" ? { "X-SistemaDocs-Request": "1" } : {}), ...(body && !form ? { "Content-Type": "application/json" } : {}) },
            body: body ? (form ? body : JSON.stringify(body)) : undefined
        });
        if (!response.ok) {
            const problem = await response.json().catch(() => ({}));
            const error = new Error(response.status === 401 ? "Tu sesión terminó. Inicia sesión y vuelve a abrir este lote." : problem.detail || problem.title || `Error ${response.status}.`);
            error.status = response.status;
            throw error;
        }
        return response.status === 204 ? null : response.json();
    }
    function notice(message, type = "info") {
        $("batchNotice").hidden = !message;
        $("batchNotice").className = `document-notice document-notice-${type}`;
        $("batchNotice").textContent = message;
    }
    function invalidate() {
        preview = null; idempotency = null;
        $("batchPreviewPanel").hidden = true;
        $("batchOnlyValid").checked = false;
    }
    function mapping() {
        return Object.fromEntries([...root.querySelectorAll("[data-batch-variable]")].map(input => [input.dataset.batchVariable, input.value === "" ? null : Number(input.value)]));
    }
    function configuration() {
        return { importacionId: imported.id, hoja: $("batchSheet").value, publicacionPlantillaId: Number($("batchPublication").value), mapeo: mapping() };
    }
    function renderMapping() {
        invalidate();
        const publication = publications.find(x => String(x.id) === $("batchPublication").value);
        const sheet = imported?.hojas.find(x => x.nombre === $("batchSheet").value);
        $("batchMappingPanel").hidden = !sheet || !publication;
        if (!sheet || !publication) return;
        $("batchMapping").innerHTML = publication.variables.filter(x => !x.automatica).map(variable => {
            const matches = sheet.encabezados.map((name, index) => ({ name, index })).filter(x => normalize(x.name) === normalize(variable.clave));
            const match = matches.length === 1 ? matches[0].index : -1;
            return `<div class="col-lg-4 col-md-6"><label class="form-label" for="map-${variable.id}">${esc(variable.clave)}${variable.obligatoria ? " *" : ""} <small class="text-muted">${esc(variable.tipo)}</small></label><select id="map-${variable.id}" class="form-select" data-batch-variable="${esc(variable.clave)}"><option value="">Sin columna / valor predeterminado</option>${sheet.encabezados.map((name, index) => `<option value="${index}" ${index === match ? "selected" : ""}>${index + 1}. ${esc(name)}</option>`).join("")}</select></div>`;
        }).join("");
        root.querySelectorAll("[data-batch-variable]").forEach(input => input.addEventListener("change", invalidate));
    }
    async function guarded(action) {
        if (busy) return;
        busy = true; $("batchSetup").disabled = true;
        try { await action(); } catch (error) { notice(error.message, "error"); }
        finally { busy = false; $("batchSetup").disabled = Boolean(activeLot); }
    }
    async function loadRecent() {
        const lots = await request(path);
        $("batchRecent").innerHTML = '<option value="">Selecciona un lote</option>' + lots.map(lot => `<option value="${lot.id}">${esc(lot.plantilla)} · ${new Date(lot.creadoEn + (lot.creadoEn.endsWith("Z") ? "" : "Z")).toLocaleString("es-MX")} · ${esc(lot.estado)} · ${lot.exitosas}/${lot.total}</option>`).join("");
        if (activeLot) $("batchRecent").value = activeLot.id;
    }
    function showLot(lot) {
        activeLot = lot;
        $("batchRecent").value = lot.id;
        $("batchResult").hidden = false;
        $("batchStateBadge").innerHTML = SistemaDocsUI.badge(lot.estado);
        $("batchSetup").disabled = true;
        $("batchProgress").value = lot.porcentaje;
        $("batchProgressText").textContent = `${lot.exitosas} / ${lot.total} generados · ${lot.pendientes} pendientes · ${lot.procesando} en proceso · ${lot.fallidas} con error · ${lot.canceladas} canceladas · ${lot.estado}`;
        $("batchMetadata").textContent = `Lote ${lot.id} · ${lot.plantilla} v${lot.version} · ${lot.usuario} · ${new Date(lot.creadoEn + (lot.creadoEn.endsWith("Z") ? "" : "Z")).toLocaleString("es-MX")}`;
        $("batchResultRows").innerHTML = lot.filas.map(row => `<tr><td>${row.fila}</td><td>${esc(row.nombre)}</td><td>${SistemaDocsUI.badge(row.estado)}${row.error ? `<small class="d-block text-danger">${esc(row.error)}</small>` : ""}</td><td>${esc(row.folio || "—")}</td><td>${row.documentoId ? `<a href="${base}/api/documentos/${row.documentoId}/pdf" target="_blank" rel="noopener">Ver PDF</a> · <a href="/Documentos?documento=${row.documentoId}">Ver documento</a>` : "—"}</td></tr>`).join("");
        $("batchResume").hidden = !["Preparado", "Pausado"].includes(lot.estado);
        $("batchPause").hidden = lot.estado !== "Procesando";
        $("batchRetry").hidden = !lot.reintentables || lot.estado === "Cancelado";
        $("batchStop").hidden = !["Preparado", "Procesando", "Pausado"].includes(lot.estado);
        $("batchResultPage").textContent = `Página ${lot.pagina} de ${lot.paginas}`;
        $("batchResultPrev").disabled = lot.pagina <= 1;
        $("batchResultNext").disabled = lot.pagina >= lot.paginas;
        $("batchZip").hidden = !lot.exitosas || ["Preparado", "Procesando", "Pausado"].includes(lot.estado) || lot.procesando > 0;
        $("batchZip").href = `${base}${path}/${lot.id}/pdfs.zip`;
        $("batchCombined").href = `${base}${path}/${lot.id}/pdf-combinado`;
        $("batchCombined").hidden = !lot.exitosas;
        $("batchFolios").href = `${base}${path}/${lot.id}/folios`;
        $("batchExcel").href = `${base}${path}/${lot.id}/reporte-excel`;
        $("batchExportScope").textContent = `PDFs existentes: ${lot.exitosas} de ${lot.total} filas. ${lot.exitosas < lot.total ? "El combinado y el ZIP son parciales: solo contienen documentos emitidos. " : ""}CSV y Excel incluyen todas las filas y sus resultados. Son derivados; no alteran el PDF oficial. El ZIP está disponible al terminar o cancelar el lote.`;
        history.replaceState(null, "", `/Documentos/Masiva?lote=${lot.id}`);
    }
    async function runLot() {
        if (!activeLot || busy) return;
        await guarded(async () => {
            showLot(await request(`${path}/${activeLot.id}/${activeLot.estado === "Pausado" ? "reanudar" : "iniciar"}`, "POST"));
            notice("El servidor procesa el lote. Puedes cerrar esta pestaña y consultar este mismo lote después.");
        });
    }
    $("batchUpload").addEventListener("click", () => guarded(async () => {
        const file = $("batchFile").files[0];
        if (!$("batchPublication").value) throw new Error("Selecciona una plantilla publicada.");
        if (!file || !/\.(xlsx|xls)$/i.test(file.name) || file.size > 5 * 1024 * 1024) throw new Error("Selecciona un .xlsx o .xls real de hasta 5 MB.");
        if (imported) { await request(`${path}/importaciones/${imported.id}`, "DELETE"); imported = null; }
        const body = new FormData(); body.append("archivo", file);
        imported = await request(`${path}/importaciones`, "POST", body);
        $("batchSheet").innerHTML = imported.hojas.map(sheet => `<option value="${esc(sheet.nombre)}">${esc(sheet.nombre)} · ${imported.totalesHojas[sheet.nombre]} filas</option>`).join("");
        renderMapping(); notice("Archivo leído. Revisa la hoja y las columnas antes de validar.");
    }));
    $("batchPublication").addEventListener("change", renderMapping);
    $("batchSheet").addEventListener("change", renderMapping);
    $("batchFile").addEventListener("change", () => { invalidate(); $("batchMappingPanel").hidden = true; });
    async function showPreview() {
        preview = await request(`${path}/preview?pagina=${previewPage}`, "POST", configuration());
        idempotency ||= crypto.randomUUID();
        const sheet = imported.hojas.find(x => x.nombre === $("batchSheet").value);
        $("batchCounts").textContent = `Filas válidas: ${preview.validas} · Filas con errores: ${preview.invalidas} · Total: ${preview.total}`;
        $("batchPreviewRows").innerHTML = preview.filas.map(row => `<tr><td>${row.fila}</td><td>${row.celdas.map((value, index) => `${esc(sheet.encabezados[index])}: ${esc(value || "(vacío)")}`).join("<br>")}</td><td>${Object.entries(row.valores).map(([key, value]) => `${esc(key)}: ${esc(value || "(vacío)")}`).join("<br>")}</td><td>${row.errores.length ? row.errores.map(error => `<span class="text-danger">${esc(error.columna)} / ${esc(error.variable)}: ${esc(error.motivo)}</span>`).join("<br>") : '<span class="status-badge status-active">Válida</span>'}</td></tr>`).join("");
        $("batchPreviewPanel").hidden = false;
        $("batchVisualRow").innerHTML = preview.filas.filter(row => !row.errores.length).map(row => `<option value="${row.fila}">Fila ${row.fila}</option>`).join("");
        $("batchVisualPreview").disabled = !$("batchVisualRow").options.length;
        $("batchPreviewPage").textContent = `Página ${previewPage} de ${Math.ceil(preview.total / 25)}`;
        $("batchPreviewPrev").disabled = previewPage <= 1;
        $("batchPreviewNext").disabled = previewPage >= Math.ceil(preview.total / 25);
        $("batchPartial").hidden = !preview.invalidas;
        $("batchOnlyValid").checked = false;
        $("batchGenerate").disabled = !preview.validas;
        notice("Previsualización lista. Todavía no se ha emitido ningún documento.");
    }
    $("batchPreview").addEventListener("click", () => guarded(async () => { previewPage = 1; await showPreview(); }));
    $("batchPreviewPrev").addEventListener("click", () => guarded(async () => { previewPage--; await showPreview(); }));
    $("batchPreviewNext").addEventListener("click", () => guarded(async () => { previewPage++; await showPreview(); }));
    $("batchVisualPreview")?.addEventListener("click", () => {
        if (busy) return;
        // Abrir durante el gesto del usuario evita el bloqueo de popup al acabar el render.
        const target = window.open("", "_blank");
        if (!target) { notice("Permite la ventana de vista previa en tu navegador y vuelve a intentarlo.", "error"); return; }
        target.opener = null; target.document.title = "Preparando vista previa";
        return guarded(async () => {
            try {
                const prepared = await request(`${path}/preview-documento?fila=${Number($("batchVisualRow").value)}`, "POST", configuration());
                if (prepared.disenoResuelto.editorMode === "oficio-v1") {
                    await window.OficioLayout.previewWindow(prepared, target);
                    notice("Vista previa paginada de muestra. No reserva folio ni genera documento oficial."); return;
                }
                const base64 = await window.DocumentoRenderer.renderPdf(prepared);
                const bytes = Uint8Array.from(atob(base64), c => c.charCodeAt(0));
                const url = URL.createObjectURL(new Blob([bytes], { type: "application/pdf" }));
                target.location.replace(url); setTimeout(() => URL.revokeObjectURL(url), 60000);
                notice("Vista previa de muestra, sin folio ni documento oficial. El resultado almacenado procede del servidor.");
            } catch (error) { target.close(); throw error; }
        });
    });
    $("batchGenerate").addEventListener("click", async () => {
        if (busy || !preview) return;
        if (preview.invalidas && !$("batchOnlyValid").checked) { notice("Confirma generar solo las filas válidas, o cancela para corregir el Excel.", "error"); return; }
        await guarded(async () => {
            // Se conserva la misma clave incluso si se pierde la respuesta de creación.
            sessionStorage.setItem("sistemadocs.pendingLot", idempotency);
            const lot = await request(path, "POST", { idempotencia: idempotency, configuracion: configuration(), soloValidas: $("batchOnlyValid").checked });
            showLot(lot); sessionStorage.removeItem("sistemadocs.pendingLot"); await loadRecent();
        });
        if (activeLot) await runLot();
    });
    $("batchCancel").addEventListener("click", () => guarded(async () => {
        if (imported) await request(`${path}/importaciones/${imported.id}`, "DELETE");
        imported = null; invalidate(); $("batchMappingPanel").hidden = true; $("batchFile").value = "";
        notice("Importación cancelada. Puedes corregir y volver a cargar el archivo.");
    }));
    $("batchResume").addEventListener("click", runLot);
    $("batchPause").addEventListener("click", () => guarded(async () => { showLot(await request(`${path}/${activeLot.id}/pausar`, "POST")); notice("Lote pausado. Las filas ya iniciadas terminan de forma segura."); }));
    $("batchStop").addEventListener("click", () => guarded(async () => {
        if (!confirm("¿Cancelar este lote? Los documentos emitidos permanecen intactos; no se revocarán.")) return;
        showLot(await request(`${path}/${activeLot.id}/cancelar`, "POST")); notice("Lote cancelado. Se conservan los documentos ya emitidos.");
    }));
    $("batchRetry").addEventListener("click", async () => {
        if (busy || !activeLot) return;
        await guarded(async () => showLot(await request(`${path}/${activeLot.id}/reintentar`, "POST")));
    });
    $("batchRefresh").addEventListener("click", () => guarded(async () => { await loadRecent(); if (activeLot) showLot(await request(`${path}/${activeLot.id}`)); }));
    $("batchRecent").addEventListener("change", () => guarded(async () => { resultPage = 1; if ($("batchRecent").value) showLot(await request(`${path}/${$("batchRecent").value}`)); }));
    $("batchNew").addEventListener("click", () => { location.href = "/Documentos/Masiva"; });
    async function refreshResult() {
        if (!activeLot) return;
        const id = activeLot.id;
        const state = await request(`${path}/${id}/estado?pagina=${resultPage}`);
        if (activeLot?.id === id) showLot(state);
    }
    $("batchResultPrev").addEventListener("click", () => guarded(async () => { resultPage--; await refreshResult(); }));
    $("batchResultNext").addEventListener("click", () => guarded(async () => { resultPage++; await refreshResult(); }));
    setInterval(async () => {
        if (!activeLot || polling || busy || document.hidden) return;
        polling = true;
        try { await refreshResult(); } catch (error) { notice(error.message, "error"); } finally { polling = false; }
    }, 3000);
    (async () => {
        try {
            publications = await request("/api/documentos/publicaciones");
            $("batchPublication").innerHTML = '<option value="">Selecciona una publicación</option>' + publications.map(item => `<option value="${item.id}">${esc(item.plantilla)} · v${item.version}</option>`).join("");
            await loadRecent();
            const id = new URLSearchParams(location.search).get("lote") || sessionStorage.getItem("sistemadocs.pendingLot");
            if (id) {
                showLot(await request(`${path}/${encodeURIComponent(id)}`));
                sessionStorage.removeItem("sistemadocs.pendingLot");
            }
        } catch (error) { notice(error.message, "error"); }
    })();
})();
