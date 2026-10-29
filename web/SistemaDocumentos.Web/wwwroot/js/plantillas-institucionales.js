/* Elementos documentales: usa los mismos objetos Fabric e historial del editor. */
window.initializeInstitutionalEditor = (editor) => {
    "use strict";
    const { root, canvas, fabric, state, showStatus, getSelectedObject, assignObjectMetadata,
        setObjectData, isObjectLocked, fitObjectInsidePage, keepObjectsInsidePage,
        getNextElementPosition, flushPendingHistory, commitCanvasChange,
        createSnapshot, restoreSnapshot, imageFromUrl, readFileAsDataUrl } = editor;
    const defaults = { originX: "center", originY: "center", cornerColor: "#2563eb", transparentCorners: false };
    const names = { signature: "Firma Responsable", stamp: "Sello", qr: "Código QR", rect: "Rectángulo",
        circle: "Círculo", line: "Línea", header: "Encabezado", footer: "Pie de página", table: "Tabla" };
    let busy = false;
    const byId = (id) => document.getElementById(id);
    const panel = document.createElement("div");
    panel.className = "institutional-elements";
    panel.innerHTML = `
        <details class="sd-disclosure" open><summary><i class="fa-solid fa-chevron-right sd-chevron" aria-hidden="true"></i><span>Institucional</span></summary><div class="sd-disclosure-body"><div class="institutional-buttons">
            <button class="sd-tool-button" type="button" data-institution="signature"><i class="fa-solid fa-signature" aria-hidden="true"></i><span>Imagen de firma</span></button>
            <button class="sd-tool-button" type="button" data-institution="stamp"><i class="fa-solid fa-stamp" aria-hidden="true"></i><span>Imagen de sello</span></button>
            <button class="sd-tool-button" type="button" data-institution="qr"><i class="fa-solid fa-qrcode" aria-hidden="true"></i><span>Código QR</span></button>
            <button class="sd-tool-button" type="button" data-institution="header"><i class="fa-solid fa-heading" aria-hidden="true"></i><span>Encabezado</span></button>
            <button class="sd-tool-button" type="button" data-institution="footer"><i class="fa-solid fa-align-center" aria-hidden="true"></i><span>Pie de página</span></button>
        </div><small>Encabezado y pie son grupos: desagrupa para editar texto o incorporar imágenes y líneas.</small></div></details>
        <details class="sd-disclosure"><summary><i class="fa-solid fa-chevron-right sd-chevron" aria-hidden="true"></i><span>Formas y tablas</span></summary><div class="sd-disclosure-body"><div class="institutional-buttons">
            <button class="sd-tool-button" type="button" data-institution="line"><i class="fa-solid fa-minus" aria-hidden="true"></i><span>Línea</span></button>
            <button class="sd-tool-button" type="button" data-institution="rect"><i class="fa-solid fa-vector-square" aria-hidden="true"></i><span>Rectángulo</span></button>
            <button class="sd-tool-button" type="button" data-institution="circle"><i class="fa-regular fa-circle" aria-hidden="true"></i><span>Círculo</span></button>
        </div><div class="template-property-grid">
            <label>Filas<input id="tableRows" class="form-control form-control-sm" type="number" min="1" max="12" value="3"></label>
            <label>Columnas<input id="tableColumns" class="form-control form-control-sm" type="number" min="1" max="8" value="3"></label>
        </div><button type="button" class="sd-tool-button" data-institution="table"><i class="fa-solid fa-table" aria-hidden="true"></i><span>Insertar tabla</span></button></div></details>
        <details class="sd-disclosure"><summary><i class="fa-solid fa-chevron-right sd-chevron" aria-hidden="true"></i><span>Archivo</span></summary><div class="sd-disclosure-body"><div class="institutional-buttons">
            <button class="sd-tool-button" type="button" id="downloadTemplateJson"><i class="fa-solid fa-file-arrow-down" aria-hidden="true"></i><span>Descargar JSON</span></button>
            <button class="sd-tool-button" type="button" id="importTemplateJson"><i class="fa-solid fa-file-arrow-up" aria-hidden="true"></i><span>Importar JSON</span></button>
            <button class="sd-tool-button" type="button" id="exportTemplatePdf"><i class="fa-solid fa-file-pdf" aria-hidden="true"></i><span>Exportar PDF</span></button>
        </div><small>Exporta una copia visual del diseño; no emite un documento oficial.</small></div></details>
        <input id="institutionImage" type="file" accept="image/png,image/jpeg,image/webp" hidden>
        <input id="institutionJson" type="file" accept=".json,application/json" hidden>`;
    root.querySelector(".template-future-note").before(panel);
    const properties = document.createElement("fieldset");
    properties.className = "template-property-group institutional-properties";
    properties.hidden = true;
    properties.innerHTML = `<legend>Elemento documental</legend>
        <label>Nombre de capa<input id="institutionName" maxlength="80" class="form-control form-control-sm"></label>
        <div id="institutionQrFields" hidden>
            <label>Contenido del QR<textarea id="institutionQrContent" maxlength="1000" rows="3" class="form-control form-control-sm"></textarea></label>
            <button type="button" id="updateInstitutionQr" class="btn btn-light btn-sm">Actualizar QR</button>
            <small>El contenido sirve para editar el diseño. El QR oficial de cada documento se resuelve en el servidor al emitir.</small>
        </div>
        <div id="institutionShapeFields" hidden>
            <label>Relleno<input id="institutionFill" type="color" class="form-control form-control-color" value="#dbeafe"></label>
            <label class="editor-check"><input id="institutionNoFill" class="form-check-input" type="checkbox"> Sin relleno</label>
            <label>Borde<input id="institutionStroke" type="color" class="form-control form-control-color" value="#1e3a5f"></label>
            <label>Grosor<input id="institutionStrokeWidth" type="number" min="0" max="30" step="1" class="form-control form-control-sm"></label>
        </div>
        <div id="institutionTableFields" hidden>
            <label>Celdas<textarea id="institutionTableText" rows="5" class="form-control form-control-sm"></textarea></label>
            <small>Una fila por línea; separa columnas con |. Conserva el número de filas y columnas.</small>
            <button type="button" id="updateInstitutionTable" class="btn btn-light btn-sm">Actualizar celdas</button>
        </div>`;
    root.querySelector(".template-layers-section").before(properties);

    const run = async (action) => {
        if (busy || state.isRestoring || state.isNavigatingHistory) return;
        busy = true;
        root.classList.add("institution-busy");
        try { await action(); }
        catch (error) { showStatus(error.message || "No se pudo completar la operación.", "error"); }
        finally { busy = false; root.classList.remove("institution-busy"); refresh(); }
    };
    const tag = (object, kind, extra = {}) => {
        assignObjectMetadata(object, kind);
        setObjectData(object, { name: names[kind] || kind, ...extra });
        object.set(defaults);
        return object;
    };
    const insert = (object, position) => {
        flushPendingHistory();
        canvas.discardActiveObject();
        fitObjectInsidePage(object);
        object.set(position || getNextElementPosition(object));
        object.setCoords();
        keepObjectsInsidePage([object]);
        canvas.add(object);
        canvas.setActiveObject(object);
        commitCanvasChange();
        showStatus("Elemento agregado al documento.", "success");
    };
    const makeQr = async (content) => {
        if (!window.qrcode) throw new Error("No se pudo cargar el generador de QR.");
        if (!content.trim() || content.length > 1000) throw new Error("Escribe entre 1 y 1000 caracteres para el QR.");
        const qr = window.qrcode(0, "M");
        qr.addData(unescape(encodeURIComponent(content)), "Byte");
        qr.make();
        // Margen silencioso de cuatro módulos, negro sobre blanco.
        const image = await imageFromUrl(qr.createDataURL(8, 32));
        image.scaleToWidth(128);
        return tag(image, "qr", { qrContent: content, variable: "{{QR}}" });
    };
    const makeTable = (rows, columns, cells) => {
        const width = Math.min(440, state.pageWidth - 48);
        const cellWidth = width / columns;
        const children = [];
        for (let row = 0; row < rows; row++) {
            for (let column = 0; column < columns; column++) {
                const left = column * cellWidth;
                const top = row * 36;
                children.push(new fabric.Rect({ left, top, originX: "left", originY: "top",
                    width: cellWidth, height: 36, fill: row === 0 ? "#e8eef6" : "#ffffff",
                    stroke: "#94a3b8", strokeWidth: 1 }));
                const text = new fabric.Textbox(cells[row][column], { left: left + 5, top: top + 5,
                    originX: "left", originY: "top", width: cellWidth - 10, fontSize: 11,
                    fontFamily: "Arial", fill: "#1e293b" });
                text.initDimensions();
                if (text.height > 25) throw new Error("Una celda contiene demasiado texto. Acórtalo para que quepa en la tabla.");
                children.push(text);
            }
        }
        return tag(new fabric.Group(children, defaults), "table", { rows, columns, cells });
    };
    const makeBand = (kind) => {
        const width = state.pageWidth - 48;
        const text = tag(new fabric.IText(kind === "header" ? "NOMBRE DE LA INSTITUCIÓN" : "Dirección · Contacto · {{FOLIO}}",
            { left: 0, top: 0, fontSize: 16, fontFamily: "Arial", fill: "#1e3a5f" }), "text", { name: "Texto institucional" });
        const line = tag(new fabric.Line([-width / 2, 26, width / 2, 26],
            { stroke: "#1e3a5f", strokeWidth: 2 }), "line");
        return tag(new fabric.Group([text, line], defaults), kind, { zone: kind });
    };
    let uploadKind = "signature";
    panel.querySelectorAll("[data-institution]").forEach((button) => button.addEventListener("click", () => {
        const kind = button.dataset.institution;
        if (kind === "signature" || kind === "stamp") {
            uploadKind = kind;
            byId("institutionImage").click();
            return;
        }
        run(async () => {
            if (kind === "qr") return insert(await makeQr("https://sistema.local/validar/DOC-000001"));
            if (kind === "header" || kind === "footer") {
                return insert(makeBand(kind), { left: state.pageWidth / 2, top: kind === "header" ? 55 : state.pageHeight - 55 });
            }
            if (kind === "table") {
                const rows = Number(byId("tableRows").value), columns = Number(byId("tableColumns").value);
                if (!Number.isInteger(rows) || rows < 1 || rows > 12 || !Number.isInteger(columns) || columns < 1 || columns > 8)
                    throw new Error("Usa de 1 a 12 filas y de 1 a 8 columnas.");
                const cells = Array.from({ length: rows }, (_, r) => Array.from({ length: columns }, (_, c) => r === 0 ? "Columna " + (c + 1) : "Dato"));
                return insert(makeTable(rows, columns, cells));
            }
            const style = { ...defaults, fill: "#dbeafe", stroke: "#1e3a5f", strokeWidth: 2 };
            const shape = kind === "rect" ? new fabric.Rect({ ...style, width: 150, height: 90 })
                : kind === "circle" ? new fabric.Circle({ ...style, radius: 50 })
                : new fabric.Line([-90, 0, 90, 0], { ...style, fill: null });
            insert(tag(shape, kind));
        });
    }));
    byId("institutionImage").addEventListener("change", () => run(async () => {
        const input = byId("institutionImage"), file = input.files[0], kind = uploadKind;
        input.value = "";
        if (!file) return;
        if (!["image/png", "image/jpeg", "image/webp"].includes(file.type) || file.size > 5 * 1024 * 1024)
            throw new Error("Usa una imagen PNG, JPG o WebP de hasta 5 MB.");
        const image = tag(await imageFromUrl(await readFileAsDataUrl(file)), kind);
        image.scaleToWidth(kind === "signature" ? 170 : 100);
        insert(image);
    }));
    const selected = () => {
        const object = getSelectedObject();
        return object && object.type.toLowerCase() !== "activeselection" && !object.isBackground ? object : null;
    };
    const refresh = () => {
        const object = selected();
        properties.hidden = !object;
        if (!object) return;
        const data = object.data || {};
        if (document.activeElement !== byId("institutionName")) byId("institutionName").value = data.name || "";
        byId("institutionQrFields").hidden = data.kind !== "qr";
        byId("institutionShapeFields").hidden = !["rect", "circle", "line"].includes(data.kind);
        byId("institutionTableFields").hidden = data.kind !== "table";
        byId("institutionQrContent").value = data.qrContent || "";
        byId("institutionFill").value = /^#[0-9a-f]{6}$/i.test(object.fill) ? object.fill : "#dbeafe";
        byId("institutionNoFill").checked = !object.fill;
        byId("institutionStroke").value = /^#[0-9a-f]{6}$/i.test(object.stroke) ? object.stroke : "#1e3a5f";
        editor.setNumericFieldValue(byId("institutionStrokeWidth"), object.strokeWidth || 0);
        byId("institutionTableText").value = data.cells?.map((row) => row.join(" | ")).join("\n") || "";
        properties.querySelectorAll("input, textarea, button").forEach((field) => field.disabled = isObjectLocked(object) || busy);
        if (data.kind === "qr") {
            object.setControlsVisibility({ ml: false, mr: false, mt: false, mb: false });
        }
    };
    root.addEventListener("editor:selection", refresh);
    byId("institutionName").addEventListener("input", () => {
        const object = selected();
        if (!object || isObjectLocked(object)) return;
        flushPendingHistory();
        setObjectData(object, { name: byId("institutionName").value.slice(0, 80) });
        commitCanvasChange();
    });
    const replace = (old, next) => {
        flushPendingHistory();
        const index = canvas.getObjects().indexOf(old);
        next.set({ ...defaults, left: old.left, top: old.top, angle: old.angle,
            scaleX: old.getScaledWidth() / next.width, scaleY: old.getScaledHeight() / next.height,
            id: old.id, data: { ...old.data, ...next.data, name: old.data.name } });
        fitObjectInsidePage(next, 0);
        next.setCoords();
        keepObjectsInsidePage([next]);
        canvas.discardActiveObject();
        canvas.remove(old);
        canvas.insertAt(index, next);
        canvas.setActiveObject(next);
        commitCanvasChange();
    };
    byId("updateInstitutionQr").addEventListener("click", () => run(async () => {
        const object = selected(), content = byId("institutionQrContent").value;
        if (!object || isObjectLocked(object) || object.data.kind !== "qr") return;
        const next = await makeQr(content);
        if (!canvas.getObjects().includes(object)) return;
        replace(object, next);
    }));
    byId("updateInstitutionTable").addEventListener("click", () => run(() => {
        const object = selected();
        if (!object || isObjectLocked(object) || object.data.kind !== "table") return;
        const { rows, columns } = object.data;
        const cells = byId("institutionTableText").value.split("\n").map((row) => row.split("|").map((cell) => cell.trim()));
        if (cells.length !== rows || cells.some((row) => row.length !== columns))
            throw new Error("Conserva " + rows + " filas y " + columns + " columnas.");
        replace(object, makeTable(rows, columns, cells));
    }));
    const applyShapeProperties = () => {
        const object = selected();
        if (!object || isObjectLocked(object)) return false;
        const field = byId("institutionStrokeWidth");
        if (!field.value || !field.checkValidity()) { showStatus("Revisa el grosor del borde (0 a 30).", "error"); return false; }
        flushPendingHistory();
        object.set({ fill: byId("institutionNoFill").checked ? null : byId("institutionFill").value,
            stroke: byId("institutionStroke").value,
            strokeWidth: Math.max(0, Math.min(30, Number(byId("institutionStrokeWidth").value) || 0)) });
        fitObjectInsidePage(object, 0);
        object.setCoords();
        keepObjectsInsidePage([object]);
        commitCanvasChange();
    };
    ["institutionFill", "institutionNoFill", "institutionStroke"].forEach(id => byId(id).addEventListener("change", applyShapeProperties));
    editor.bindNumericInput(byId("institutionStrokeWidth"), applyShapeProperties, { sync: refresh });
    // QR cuadrado incluso al editar las dimensiones o usar Shift al redimensionar.
    const squareQr = (object, useHeight = false) => {
        if (object?.data?.kind !== "qr") return;
        const scale = useHeight ? object.scaleY : object.scaleX;
        object.set({ scaleX: scale, scaleY: scale });
        fitObjectInsidePage(object, 0);
        object.setCoords();
        keepObjectsInsidePage([object]);
    };
    canvas.on("object:scaling", ({ target }) => squareQr(target));
    // La edición numérica confirmada conserva la proporción en el editor principal.
    const download = async (blob, name) => {
        const id = name.endsWith(".pdf") ? "lastPdfDownload" : "lastJsonDownload";
        const link = byId(id) || document.createElement("a");
        link.id = id;
        link.className = "btn btn-link btn-sm";
        link.href = await readFileAsDataUrl(blob);
        link.download = name;
        link.textContent = "Descargar " + name;
        panel.append(link);
        link.click();
    };
    byId("downloadTemplateJson").addEventListener("click", () => run(() => {
        flushPendingHistory();
        return download(new Blob([createSnapshot()], { type: "application/json" }), "plantilla.json");
    }));
    byId("importTemplateJson").addEventListener("click", () => byId("institutionJson").click());
    byId("institutionJson").addEventListener("change", () => run(async () => {
        const input = byId("institutionJson"), file = input.files[0];
        input.value = "";
        if (!file) return;
        if (file.size > 15 * 1024 * 1024) throw new Error("El JSON supera 15 MB.");
        const parsed = JSON.parse(await file.text()), snapshot = parsed.snapshot || parsed;
        window.DocumentoLayout.validate(snapshot);
        if (!snapshot.canvas || !Array.isArray(snapshot.canvas.objects)) throw new Error("El archivo no es una plantilla válida.");
        let count = 0;
        const validate = (objects) => objects.forEach((object) => {
            if (++count > 1000) throw new Error("La plantilla contiene demasiados elementos.");
            if (!["itext", "i-text", "text", "textbox", "image", "group", "line", "rect", "circle"].includes(String(object.type).toLowerCase()))
                throw new Error("La plantilla contiene un tipo de elemento no compatible.");
            if (object.src && !/^data:image\/(png|jpeg|webp|gif);base64,/i.test(object.src))
                throw new Error("Las imágenes deben estar incluidas en el JSON, sin enlaces externos.");
            if (object.objects) validate(object.objects);
        });
        validate(snapshot.canvas.objects);
        flushPendingHistory();
        const previous = createSnapshot();
        try { await restoreSnapshot(JSON.stringify(snapshot)); commitCanvasChange(); }
        catch (error) { await restoreSnapshot(previous); throw error; }
        showStatus("Plantilla importada. Puedes deshacer la importación.", "success");
    }));
    byId("exportTemplatePdf").addEventListener("click", () => run(async () => {
        if (!window.jspdf?.jsPDF) throw new Error("No se pudo cargar la exportación PDF.");
        // Copia separada: no altera zoom, selección ni historial del documento.
        const output = new fabric.StaticCanvas(document.createElement("canvas"), { width: state.pageWidth, height: state.pageHeight });
        try {
            await output.loadFromJSON(JSON.parse(createSnapshot()).canvas);
            window.DocumentoLayout.applyCanvas(output);
            output.renderAll();
            const pdf = new window.jspdf.jsPDF({ unit: "pt", format: [state.pageWidth, state.pageHeight],
                orientation: state.orientation === "landscape" ? "landscape" : "portrait" });
            pdf.addImage(output.toDataURL({ format: "png", multiplier: 3 }), "PNG", 0, 0, state.pageWidth, state.pageHeight);
            await download(pdf.output("blob"), "plantilla-prueba.pdf");
            showStatus("PDF de prueba exportado.", "success");
        } finally { await output.dispose(); }
    }));
    refresh();
};
