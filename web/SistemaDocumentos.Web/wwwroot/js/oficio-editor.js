(() => {
    "use strict";
    const root = document.getElementById("templateEditor"); if (root?.dataset.editorMode !== "oficio-v1") return;
    const $ = id => document.getElementById(id), key = "sistema-documentos.oficios.v1", Delta = Quill.import("delta"), Parchment = Quill.import("parchment");
    window.DocumentoLayout?.fillFontSelect($("oficioFont")); window.DocumentoLayout?.ensureFonts().catch(() => {});
    for (const [name, style] of [["lineHeight", "line-height"], ["spaceBefore", "margin-top"], ["spaceAfter", "margin-bottom"]]) {
        class NumericBlockStyle extends Parchment.StyleAttributor {
            add(node, value) {
                const number = Number(value), spacing = style !== "line-height";
                if (!Number.isFinite(number) || number < (spacing ? 0 : 1) || number > (spacing ? 36 : 2)) return false;
                return super.add(node, spacing ? number + "pt" : String(number));
            }
            value(node) {
                const raw = super.value(node); return raw ? String(parseFloat(raw)) : raw;
            }
        }
        Quill.register(new NumericBlockStyle(name, style, { scope: Parchment.Scope.BLOCK }), true);
    }
    const BlockEmbed = Quill.import("blots/block/embed");
    class PageBreak extends BlockEmbed { static blotName = "pageBreak"; static tagName = "div"; static className = "ql-page-break";
        static create() { const e = super.create(); e.textContent = "Salto de página"; e.setAttribute("contenteditable", "false"); return e; }
        static value() { return true; }
    } Quill.register(PageBreak);
    const formats = ["bold", "italic", "underline", "align", "list", "link", "lineHeight", "spaceBefore", "spaceAfter", "pageBreak"];
    // CVE-2025-15056 affects Quill HTML export for formula/video embeds. They are excluded,
    // and even clipboard HTML export uses our safe DOM serializer instead of blot-provided HTML.
    Quill.prototype.getSemanticHTML = function(index = 0, length = this.getLength()) {
        if (typeof index === "object") { length = index.length; index = index.index; }
        return OficioLayout.clipboardHtml(this.getContents(index, length).ops);
    };
    const quill = new Quill("#oficioBody", { theme: "snow", formats, modules: { toolbar: "#oficioToolbar", history: { delay: 500, maxStack: 100, userOnly: true } } });
    quill.root.setAttribute("aria-label", "Cuerpo del oficio");
    let design = OficioLayout.defaults(), range = { index: 0, length: 0 };
    const status = message => { $("templateEditorStatus").textContent = SistemaDocsUI.message(message); };
    const normalizeDelta = delta => ({ ops: delta.ops.map(op => {
        const result = { insert: op.insert }; const attributes = {};
        for (const [k,v] of Object.entries(op.attributes || {})) {
            if (!formats.includes(k)) continue;
            if (["lineHeight", "spaceBefore", "spaceAfter"].includes(k)) attributes[k] = parseFloat(v); else attributes[k] = v;
        }
        if (Object.keys(attributes).length) result.attributes = attributes; return result;
    }) });
    // Paste HTML is parsed inertly, converted to the allowed Delta; never inserted verbatim.
    const sanitizePaste = html => {
        // Template content stays detached/inert; no image/iframe request while parsing pasted markup.
        const template = document.createElement("template"); template.innerHTML = html;
        template.content.querySelectorAll("script,style,iframe,object,embed,svg,math,img,video,audio,form,input,button,link,meta,template").forEach(n => n.remove());
        for (const e of template.content.querySelectorAll("*")) {
            const align = e.style.textAlign, height = e.style.lineHeight, weight = e.style.fontWeight, italic = e.style.fontStyle, underline = e.style.textDecoration,
                href = e.tagName === "A" && OficioLayout.safeLink(e.getAttribute("href"));
            for (const a of [...e.attributes]) e.removeAttribute(a.name);
            if (href) e.setAttribute("href", href);
            if (["left", "center", "right", "justify"].includes(align)) e.style.textAlign = align;
            if (["1", "1.15", "1.5", "2"].includes(height)) e.style.lineHeight = height;
            if (["bold", "700"].includes(weight)) e.style.fontWeight = "bold";
            if (italic === "italic") e.style.fontStyle = "italic";
            if (underline === "underline") e.style.textDecoration = "underline";
        }
        return template.innerHTML;
    };
    quill.clipboard.addMatcher("SCRIPT,IFRAME,OBJECT,EMBED,SVG,IMG", () => new Delta());
    quill.clipboard.addMatcher("A", (node, delta) => { const href = OficioLayout.safeLink(node.getAttribute("href"));
        for (const op of delta.ops) { if (op.attributes?.link && !href) delete op.attributes.link; else if (href) op.attributes = { ...op.attributes, link: href }; } return delta; });
    quill.root.addEventListener("paste", event => {
        const data = event.clipboardData; if (!data) return; event.preventDefault(); event.stopImmediatePropagation();
        const html = data.getData("text/html"), selection = quill.getSelection(true) || range;
        const incoming = html ? quill.clipboard.convert({ html: sanitizePaste(html) }) : new Delta().insert(data.getData("text/plain"));
        quill.updateContents(new Delta().retain(selection.index).delete(selection.length).concat(incoming), "user");
        quill.setSelection(selection.index + incoming.length(), 0, "silent");
    }, true);
    quill.on("selection-change", r => { if (r) range = r; });
    const sync = () => {
        for (const e of root.querySelectorAll("[data-oficio-field]")) e.value = design.oficio.fields[e.dataset.oficioField] || "";
        for (const e of root.querySelectorAll("[data-margin]")) e.value = design.oficio.margins[e.dataset.margin];
        $("oficioWidth").value = DocumentoLayout.ptToMm(design.pageWidth).toFixed(3); $("oficioHeight").value = DocumentoLayout.ptToMm(design.pageHeight).toFixed(3);
        $("oficioFormat").value = design.format || "custom"; $("oficioOrientation").value = design.pageWidth > design.pageHeight ? "landscape" : "portrait";
        $("oficioFont").value = design.oficio.fontFamily; $("oficioFontSize").value = design.oficio.fontSize;
        $("oficioHeaderMode").value = design.oficio.headerMode; $("oficioFooterMode").value = design.oficio.footerMode;
        $("oficioShowLogo").checked = design.oficio.showLogo; $("oficioShowQr").checked = design.oficio.showQr;
        const marker = design.canvas.objects.find(x => x.data?.kind === "firmante");
        if (marker && ![...$("oficioSigner").options].some(x => x.value === String(marker.data.firmaId))) $("oficioSigner").add(new Option("Firma histórica " + marker.data.firmaId, marker.data.firmaId));
        $("oficioSigner").value = marker?.data?.firmaId || ""; $("oficioShowSeal").checked = marker?.data?.mostrarSello || false;
        $("oficioBody").style.width = (design.pageWidth - design.oficio.margins.left - design.oficio.margins.right) + "pt";
        quill.root.style.fontFamily = design.oficio.fontFamily; quill.root.style.fontSize = design.oficio.fontSize + "pt"; quill.root.style.lineHeight = String(design.oficio.lineHeight);
    };
    const snapshot = () => {
        if (root.querySelector("input:invalid")) throw Error("Corrige los valores inválidos antes de guardar.");
        const copy = structuredClone(design); copy.oficio.body = normalizeDelta(quill.getContents());
        return OficioLayout.validate(copy);
    };
    const replaceDocument = async d => {
        if (d.editorMode !== "oficio-v1") throw Error("Esta plantilla pertenece al editor visual.");
        OficioLayout.validate(d); design = structuredClone(d); quill.setContents(design.oficio.body, "silent"); quill.history.clear(); sync(); status("Oficio cargado. El JSON conserva párrafos y formato.");
    };
    const newDocument = () => replaceDocument(OficioLayout.defaults());
    for (const e of root.querySelectorAll("[data-oficio-field]")) e.addEventListener("input", () => { design.oficio.fields[e.dataset.oficioField] = e.value; });
    for (const e of root.querySelectorAll("[data-margin]")) e.addEventListener("change", () => { if (e.checkValidity()) { design.oficio.margins[e.dataset.margin] = Number(e.value); sync(); } });
    $("oficioFormat").addEventListener("change", () => { const p = DocumentoLayout.formats[$("oficioFormat").value]; design.format = $("oficioFormat").value; if (p) { const horizontal = $("oficioOrientation").value === "landscape"; design.pageWidth = horizontal ? p.height : p.width; design.pageHeight = horizontal ? p.width : p.height; } sync(); });
    $("oficioOrientation").addEventListener("change", () => { const horizontal = $("oficioOrientation").value === "landscape"; if ((design.pageWidth > design.pageHeight) !== horizontal) [design.pageWidth, design.pageHeight] = [design.pageHeight, design.pageWidth]; sync(); });
    for (const [id, key] of [["oficioWidth", "pageWidth"], ["oficioHeight", "pageHeight"]]) $(id).addEventListener("change", () => { if ($(id).checkValidity()) { design[key] = DocumentoLayout.mmToPt(Number($(id).value)); design.format = "custom"; sync(); } });
    for (const [id, key] of [["oficioFont", "fontFamily"], ["oficioFontSize", "fontSize"], ["oficioHeaderMode", "headerMode"], ["oficioFooterMode", "footerMode"]]) $(id).addEventListener("change", () => { if ($(id).checkValidity()) { design.oficio[key] = key === "fontSize" ? Number($(id).value) : $(id).value; sync(); } });
    for (const [id, key] of [["oficioShowLogo", "showLogo"], ["oficioShowQr", "showQr"]]) $(id).addEventListener("change", () => { design.oficio[key] = $(id).checked; });
    for (const [id, key] of [["oficioLineHeight", "lineHeight"], ["oficioSpaceBefore", "spaceBefore"], ["oficioSpaceAfter", "spaceAfter"]]) $(id).addEventListener("change", () => { if ($(id).checkValidity()) quill.formatLine(range.index, range.length, key, $(id).value, "user"); });
    const insertVariable = key => { key = key.toUpperCase().trim(); if (!/^[A-Z][A-Z0-9_]{0,79}$/.test(key)) return status("Usa un nombre de variable con letras, números o guion bajo."); const index = range.index; quill.insertText(index, "{{" + key + "}}", "user"); quill.setSelection(index + key.length + 4, 0, "silent"); };
    $("oficioInsertVariable").addEventListener("click", () => insertVariable($("oficioVariable").value));
    root.querySelectorAll("[data-oficio-variable]").forEach(b => b.addEventListener("click", () => insertVariable(b.dataset.oficioVariable)));
    $("oficioInsertLink").addEventListener("click", () => { const href = OficioLayout.safeLink($("oficioLink").value); if (!href) return status("Solo se admiten enlaces HTTP/HTTPS sin credenciales."); if (!range.length) return status("Selecciona el texto que llevará el enlace."); quill.formatText(range.index, range.length, "link", href, "user"); });
    $("oficioUndo").addEventListener("click", () => quill.history.undo()); $("oficioRedo").addEventListener("click", () => quill.history.redo());
    quill.keyboard.addBinding({ key: "y", shortKey: true }, () => { quill.history.redo(); return false; });
    $("oficioPageBreak").addEventListener("click", () => { const index = range.index; quill.insertText(index, "\n", "user"); quill.insertEmbed(index + 1, "pageBreak", true, "user"); quill.insertText(index + 2, "\n", "user"); });
    const updateSigner = () => {
        const id = Number($("oficioSigner").value); design.canvas.objects = design.canvas.objects.filter(x => x.data?.kind !== "firmante");
        if (id) design.canvas.objects.push({ type: "Group", width: 300, height: 170, left: 0, top: 0, objects: [], data: { kind: "firmante", marcador: "FIRMA_RESPONSABLE", modo: "fijo", firmaId: id,
            mostrarFirma: true, mostrarNombre: true, mostrarCargo: true, mostrarInstitucion: false, mostrarSello: $("oficioShowSeal").checked, firmanteFontSize: 13, firmanteColor: "#1f2937" } });
    };
    $("oficioSigner").addEventListener("change", updateSigner); $("oficioShowSeal").addEventListener("change", updateSigner);
    SistemaDocsUI.fetch(root.dataset.apiBaseUrl + "/api/firmantes/opciones", { credentials: "include" }).then(r => r.ok ? r.json() : []).then(items => { for (const i of items) $("oficioSigner").add(new Option(`${i.nombre} · ${i.cargo} · firma v${i.firmaVersion} · ${i.institucion}`, i.firmaId)); }).catch(() => status("No se pudieron consultar los firmantes; revisa la API."));
    $("previewTemplate").addEventListener("click", async () => {
        try {
            const values = JSON.parse($("oficioPreviewValues").value); if (!values || Array.isArray(values) || typeof values !== "object") throw Error("Los valores de ejemplo deben ser un objeto JSON.");
            let d = snapshot();
            if (SistemaDocumentosPlantillasApi.isReady) d = await SistemaDocumentosPlantillasApi.previewDesign(d, values);
            else d = OficioLayout.replace(d, { ...values, INSTITUCION: "Institución (vista previa)", NUMERO_DOCUMENTO: "VISTA PREVIA", FOLIO: "VISTA PREVIA" });
            bootstrap.Modal.getOrCreateInstance($("templatePreviewModal")).show();
            const pages = await OficioLayout.render({ disenoResuelto: d, urlValidacion: "https://example.invalid/vista-previa" }, $("oficioPreviewPages"));
            status(`Vista previa: ${pages} página(s). No se reservó folio ni se emitió documento.`);
        } catch (e) { status(e.message); }
    });
    const saveLocal = () => { try { localStorage.setItem(key, JSON.stringify(snapshot())); status("Borrador de oficio guardado localmente."); } catch (e) { status(e.message); } };
    $("oficioLocalSave").addEventListener("click", saveLocal);
    $("saveTemplate").addEventListener("click", () => SistemaDocumentosPlantillasApi.isReady ? SistemaDocumentosPlantillasApi.saveCurrent() : saveLocal());
    $("oficioExportJson").addEventListener("click", () => { try { const url = URL.createObjectURL(new Blob([JSON.stringify(snapshot(), null, 2)], { type: "application/json" })); const a = document.createElement("a"); a.href = url; a.download = "oficio-diseno.json"; a.click(); setTimeout(() => URL.revokeObjectURL(url), 1000); } catch(e) { status(e.message); } });
    $("oficioImportTrigger").addEventListener("click", () => $("oficioImportJson").click());
    $("oficioImportJson").addEventListener("change", async e => { try { const file = e.target.files[0]; if (!file || file.size > 1024 * 1024) throw Error("Selecciona un JSON de máximo 1 MB."); await replaceDocument(JSON.parse(await file.text())); } catch(err) { status(err.message); } finally { e.target.value = ""; } });
    newDocument();
    try { const saved = localStorage.getItem(key); if (saved) replaceDocument(JSON.parse(saved)); } catch(e) { status("Borrador local no válido: " + e.message); }
    const editor = { root, createSnapshot: () => JSON.stringify(snapshot()), replaceDocument, newDocument, showStatus: status };
    window.SistemaDocumentosOficios = { editor, quill, snapshot, sanitizePaste, replaceDocument };
    SistemaDocumentosPlantillasApi.initialize(editor);
})();
