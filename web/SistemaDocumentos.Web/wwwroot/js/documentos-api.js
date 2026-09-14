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
    let publications = [];
    let documents = [];

    const escapeHtml = (value) => String(value ?? "")
        .replaceAll("&", "&amp;").replaceAll("<", "&lt;").replaceAll(">", "&gt;")
        .replaceAll('"', "&quot;").replaceAll("'", "&#039;");

    const formatDate = (value) => value
        ? new Intl.DateTimeFormat("es-MX", { dateStyle: "medium" }).format(new Date(value))
        : "No aplica";

    const request = async (path, options = {}) => {
        const { headers: extraHeaders, ...requestOptions } = options;
        const method = (options.method || "GET").toUpperCase();
        const response = await fetch(`${apiBase}${path}`, {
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
            const statusClass = document.estado === "Vencido" ? "status-expired" : document.estado === "Cancelado" ? "status-cancelled" : "status-active";
            return `<tr>
                <td><strong>${escapeHtml(document.folio)}</strong><small class="document-template-version">${escapeHtml(document.plantilla)} · v${escapeHtml(document.versionPlantilla)}</small></td>
                <td>${escapeHtml(document.tipoDocumento)}</td>
                <td>${escapeHtml(document.propietario)}</td>
                <td>${escapeHtml(formatDate(document.emitidoEn))}</td>
                <td>${escapeHtml(formatDate(document.venceEl))}</td>
                <td><span class="status-badge ${statusClass}">${escapeHtml(document.estado)}</span></td>
                <td class="text-end"><button class="action-button" type="button" data-open-pdf="${document.id}" title="Abrir PDF" aria-label="Abrir PDF ${escapeHtml(document.folio)}"><i class="fa-regular fa-file-pdf"></i></button></td>
            </tr>`;
        }).join("");
    };

    const loadDocuments = async () => {
        try {
            documents = await request("/api/documentos");
            renderDocuments();
            showNotice("");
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

    const makeQrDataUrl = (content) => {
        if (!window.qrcode) throw new Error("No se cargó el generador de códigos QR.");
        const qr = window.qrcode(0, "M");
        qr.addData(unescape(encodeURIComponent(content)), "Byte");
        qr.make();
        const cellSize = 8;
        const margin = 32;
        return {
            src: qr.createDataURL(cellSize, margin),
            size: qr.getModuleCount() * cellSize + margin * 2
        };
    };

    const updateQrSources = (objects, validationUrl) => {
        for (const object of objects || []) {
            if (object?.type === "FabricText") {
                object.type = "IText";
                object.originX ??= "left";
                object.originY ??= "top";
            }
            if (object?.data?.kind === "qr") {
                const generated = makeQrDataUrl(object.data.qrContent || validationUrl);
                const currentWidth = Number(object.width || generated.size) * Number(object.scaleX ?? 1);
                const currentHeight = Number(object.height || generated.size) * Number(object.scaleY ?? 1);
                const displaySize = Math.min(currentWidth, currentHeight);
                object.src = generated.src;
                object.width = generated.size;
                object.height = generated.size;
                object.cropX = 0;
                object.cropY = 0;
                object.scaleX = displaySize / generated.size;
                object.scaleY = displaySize / generated.size;
            }
            if (Array.isArray(object?.objects)) updateQrSources(object.objects, validationUrl);
        }
    };

    const renderPdf = async (prepared) => {
        if (!window.fabric?.StaticCanvas || !window.jspdf?.jsPDF) {
            throw new Error("No se pudieron cargar las librerías de renderizado PDF.");
        }

        const snapshot = structuredClone(prepared.disenoResuelto);
        updateQrSources(snapshot.canvas?.objects, prepared.urlValidacion);
        const width = Number(snapshot.pageWidth || prepared.anchoPt);
        const height = Number(snapshot.pageHeight || prepared.altoPt);
        const output = new window.fabric.StaticCanvas(document.createElement("canvas"), { width, height });
        try {
            await output.loadFromJSON(snapshot.canvas);
            output.setDimensions({ width, height });
            output.renderAll();
            const orientation = width > height ? "landscape" : "portrait";
            const pdf = new window.jspdf.jsPDF({ unit: "pt", format: [width, height], orientation, compress: true });
            const image = output.toDataURL({ format: "png", multiplier: 3 });
            pdf.addImage(image, "PNG", 0, 0, width, height, undefined, "FAST");
            return pdf.output("datauristring").split(",")[1];
        } finally {
            await output.dispose();
        }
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
        if (!form.reportValidity()) return;
        if (!publicationSelect.value) {
            showStatus("Selecciona una plantilla publicada.", "error");
            return;
        }

        generateButton.disabled = true;
        status.hidden = true;
        try {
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
            showStatus(`Renderizando ${prepared.folio} en PDF...`, "info");
            const pdfBase64 = await renderPdf(prepared);
            showStatus("Guardando documento, datos y PDF...", "info");
            const document = await request("/api/documentos/generar", {
                method: "POST",
                body: JSON.stringify({ preparacionId: prepared.preparacionId, pdfBase64 })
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
        }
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
