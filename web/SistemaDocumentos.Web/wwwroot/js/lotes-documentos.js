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
    let idempotency = null, running = false, stopRequested = false, busy = false;

    async function request(url, method = "GET", body) {
        const form = body instanceof FormData;
        const response = await fetch(base + url, {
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
        if (busy || running) return;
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
        $("batchSetup").disabled = true;
        const processed = lot.exitosas + lot.fallidas;
        $("batchProgress").value = lot.total ? 100 * processed / lot.total : 0;
        $("batchProgressText").textContent = `${lot.exitosas} / ${lot.total} documentos generados · ${lot.fallidas} filas con error · ${lot.estado}${running ? " · Generando…" : ""}`;
        $("batchMetadata").textContent = `Lote ${lot.id} · ${lot.plantilla} v${lot.version} · ${lot.usuario} · ${new Date(lot.creadoEn + (lot.creadoEn.endsWith("Z") ? "" : "Z")).toLocaleString("es-MX")}`;
        $("batchResultRows").innerHTML = lot.filas.map(row => `<tr><td>${row.fila}</td><td>${esc(row.nombre)}</td><td><span class="status-badge ${row.estado === "Exitoso" ? "status-active" : ""}">${esc(row.estado)}</span>${row.error ? `<small class="d-block text-danger">${esc(row.error)}</small>` : ""}</td><td>${esc(row.folio || "—")}</td><td>${row.documentoId ? `<a href="${base}/api/documentos/${row.documentoId}/pdf" target="_blank" rel="noopener">Ver PDF</a> · <a href="/Documentos?documento=${row.documentoId}">Ver documento</a>` : "—"}</td></tr>`).join("");
        $("batchResume").hidden = running || !lot.filas.some(row => ["Pendiente", "Procesando"].includes(row.estado));
        $("batchPause").hidden = !running;
        $("batchRetry").hidden = running || !lot.filas.some(row => row.estado === "Fallido");
        $("batchNew").disabled = running;
        $("batchRecent").disabled = running;
        $("batchZip").hidden = !lot.exitosas;
        $("batchZip").href = `${base}${path}/${lot.id}/pdfs.zip`;
        history.replaceState(null, "", `/Documentos/Masiva?lote=${lot.id}`);
    }
    async function runLot() {
        if (running || !activeLot) return;
        running = true; stopRequested = false;
        const id = activeLot.id;
        showLot(activeLot);
        notice("Generando una fila a la vez. Si recargas, abre este lote y pulsa Reanudar pendientes.");
        try {
            const lot = await request(`${path}/${id}`);
            for (const row of lot.filas.filter(row => ["Pendiente", "Procesando"].includes(row.estado))) {
                if (stopRequested) break;
                const result = await request(`${path}/${id}/filas/${row.fila}/preparar`, "POST");
                if (!result.documentoId) {
                    let pdfBase64;
                    try { pdfBase64 = await window.DocumentoRenderer.renderPdf(result.preparado); }
                    catch {
                        await request(`${path}/${id}/filas/${row.fila}/fallar`, "POST");
                        showLot(await request(`${path}/${id}`));
                        continue;
                    }
                    // Una respuesta perdida se resuelve consultando/reanudando el mismo lote.
                    // No se marca fallida ni se crea una emisión nueva ante un error de red.
                    await request(`${path}/${id}/filas/${row.fila}/confirmar`, "POST", { preparacionId: result.preparado.preparacionId, pdfBase64 });
                }
                showLot(await request(`${path}/${id}`));
                await new Promise(resolve => setTimeout(resolve, 0));
            }
            notice(stopRequested ? "Lote pausado. Los documentos confirmados están guardados." : "Procesamiento terminado. Revisa los resultados de cada fila.", "success");
        } catch (error) { notice(`Proceso pausado: ${error.message} Reanuda este mismo lote para evitar emisiones repetidas.`, "error"); }
        finally {
            running = false;
            try { showLot(await request(`${path}/${id}`)); await loadRecent(); }
            catch { showLot(activeLot); }
        }
    }
    $("batchUpload").addEventListener("click", () => guarded(async () => {
        const file = $("batchFile").files[0];
        if (!$("batchPublication").value) throw new Error("Selecciona una plantilla publicada.");
        if (!file || !/\.xlsx$/i.test(file.name) || file.size > 5 * 1024 * 1024) throw new Error("Selecciona un .xlsx de hasta 5 MB.");
        if (imported) { await request(`${path}/importaciones/${imported.id}`, "DELETE"); imported = null; }
        const body = new FormData(); body.append("archivo", file);
        imported = await request(`${path}/importaciones`, "POST", body);
        $("batchSheet").innerHTML = imported.hojas.map(sheet => `<option value="${esc(sheet.nombre)}">${esc(sheet.nombre)} · ${sheet.filas.length} filas</option>`).join("");
        renderMapping(); notice("Archivo leído. Revisa la hoja y las columnas antes de validar.");
    }));
    $("batchPublication").addEventListener("change", renderMapping);
    $("batchSheet").addEventListener("change", renderMapping);
    $("batchFile").addEventListener("change", () => { invalidate(); $("batchMappingPanel").hidden = true; });
    $("batchPreview").addEventListener("click", () => guarded(async () => {
        preview = await request(`${path}/preview`, "POST", configuration());
        idempotency = crypto.randomUUID();
        const sheet = imported.hojas.find(x => x.nombre === $("batchSheet").value);
        $("batchCounts").textContent = `Filas válidas: ${preview.validas} · Filas con errores: ${preview.invalidas} · Total: ${preview.total}`;
        $("batchPreviewRows").innerHTML = preview.filas.map(row => `<tr><td>${row.fila}</td><td>${row.celdas.map((value, index) => `${esc(sheet.encabezados[index])}: ${esc(value || "(vacío)")}`).join("<br>")}</td><td>${Object.entries(row.valores).map(([key, value]) => `${esc(key)}: ${esc(value || "(vacío)")}`).join("<br>")}</td><td>${row.errores.length ? row.errores.map(error => `<span class="text-danger">${esc(error.columna)} / ${esc(error.variable)}: ${esc(error.motivo)}</span>`).join("<br>") : '<span class="status-badge status-active">Válida</span>'}</td></tr>`).join("");
        $("batchPreviewPanel").hidden = false;
        $("batchPartial").hidden = !preview.invalidas;
        $("batchOnlyValid").checked = false;
        $("batchGenerate").disabled = !preview.validas;
        notice("Previsualización lista. Todavía no se ha emitido ningún documento.");
    }));
    $("batchGenerate").addEventListener("click", async () => {
        if (busy || running || !preview) return;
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
    $("batchPause").addEventListener("click", () => { stopRequested = true; notice("Se pausará cuando termine la fila actual."); });
    $("batchRetry").addEventListener("click", async () => {
        if (running || busy || !activeLot) return;
        await guarded(async () => showLot(await request(`${path}/${activeLot.id}/reintentar`, "POST")));
        await runLot();
    });
    $("batchRefresh").addEventListener("click", () => guarded(async () => { await loadRecent(); if (activeLot) showLot(await request(`${path}/${activeLot.id}`)); }));
    $("batchRecent").addEventListener("change", () => guarded(async () => { if ($("batchRecent").value) showLot(await request(`${path}/${$("batchRecent").value}`)); }));
    $("batchNew").addEventListener("click", () => { if (!running) location.href = "/Documentos/Masiva"; });
    window.addEventListener("beforeunload", event => { if (running) { event.preventDefault(); event.returnValue = ""; } });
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
