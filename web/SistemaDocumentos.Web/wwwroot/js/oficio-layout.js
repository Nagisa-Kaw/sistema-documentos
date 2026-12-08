/* Shared semantic DOM and pagination. No HTML from the document is executed. */
(() => {
    "use strict";
    const mode = "oficio-v1", maxPages = 60;
    const defaults = () => ({ editorMode: mode, format: "letter", pageWidth: 612, pageHeight: 792, canvas: { objects: [] },
        oficio: { fields: { membrete: "{{INSTITUCION}}", numero: "Oficio {{NUMERO_DOCUMENTO}}", lugarFecha: "Lugar, {{FECHA}}",
            destinatario: "{{NOMBRE}}", cargoDestinatario: "", institucionDestinatario: "", asunto: "", cierre: "Atentamente", pie: "{{INSTITUCION}}" },
            body: { ops: [{ insert: "Por medio del presente se le informa sobre {{CURSO}}.\n" }] }, margins: { top: 36, bottom: 36, left: 54, right: 54 },
            fontFamily: "Arial", fontSize: 11, lineHeight: 1.5, headerMode: "all", footerMode: "all", showLogo: false, showQr: true } });
    const css = `
        .oficio-pages { display:block; color:#182336; }
        .oficio-paper { box-sizing:border-box; background:white; position:relative; margin:0 auto 20px; overflow:visible; box-shadow:0 3px 18px #1a31551f; }
        .oficio-header { display:flex; align-items:center; gap:14pt; padding-bottom:12pt; border-bottom:1pt solid #254a72; margin-bottom:12pt; }
        .oficio-header img { width:52pt; height:52pt; object-fit:contain; }
        .oficio-header-text { white-space:pre-wrap; font-size:12pt; font-weight:bold; overflow-wrap:anywhere; }
        .oficio-content { overflow:visible; position:relative; }
        .oficio-content p { margin:0 0 8pt; white-space:pre-wrap; overflow-wrap:anywhere; }
        .oficio-list { display:flex; gap:8pt; }
        .oficio-list-prefix { width:18pt; flex-shrink:0; text-align:right; }
        .oficio-list-text { flex:1; min-width:0; }
        .oficio-footer { position:absolute; display:flex; align-items:center; justify-content:space-between; gap:12pt; font-size:8pt; border-top:.5pt solid #ccd3db; padding-top:5pt; }
        .oficio-footer-text { white-space:pre-wrap; overflow-wrap:anywhere; }
        .oficio-footer img { width:68pt; height:68pt; }
        .oficio-close { break-inside:avoid; padding-top:10pt; }
        .oficio-signature { display:block; max-width:100%; object-fit:contain; margin:4pt 0; }
        .oficio-page-label { color:#65728a; text-align:center; font:12px Arial; margin:5px; }
        .oficio-pages a { color:#174f89; text-decoration:underline; }
        @media print { html,body { margin:0!important; padding:0!important; background:white; } .oficio-paper { margin:0!important; box-shadow:none; break-after:page; }
          .oficio-paper:last-child { break-after:auto; } .oficio-page-label { display:none; } * { -webkit-print-color-adjust:exact; print-color-adjust:exact; } }
    `;
    const text = (tag, content, className = "") => { const e = document.createElement(tag); e.textContent = content || ""; e.className = className; return e; };
    const safeLink = value => { try { const u = new URL(value); return ["http:", "https:"].includes(u.protocol) && !u.username && !u.password && !/[\x00-\x1f]/.test(value) ? u.href : null; } catch { return null; } };
    const replace = (design, values) => {
        const copy = structuredClone(design);
        const visit = o => { if (!o || typeof o !== "object") return; for (const k of Object.keys(o)) {
            if (typeof o[k] === "string") o[k] = o[k].replace(/\{\{\s*([A-Z0-9_]+)\s*\}\}/gi, (whole, key) => values[key.toUpperCase()] ?? whole);
            else visit(o[k]);
        } }; visit(copy); return copy;
    };
    const validate = d => {
        DocumentoLayout.validate(d);
        if (d.editorMode !== mode || !d.oficio?.body?.ops || !Array.isArray(d.oficio.body.ops)) throw Error("JSON de oficio no válido.");
        if (d.canvas.objects.some(o => !["firmante", "institutionLogo"].includes(o.data?.kind))) throw Error("Los elementos visuales libres pertenecen al editor visual, no al cuerpo del oficio.");
        const o = d.oficio;
        if (!DocumentoLayout.isAllowedFont(o.fontFamily) || !(o.fontSize >= 8 && o.fontSize <= 24) || !(o.lineHeight >= 1 && o.lineHeight <= 2)) throw Error("Fuente o interlineado no válidos.");
        for (const key of ["top", "bottom", "left", "right"]) DocumentoLayout.finite(o.margins[key], 18, 144, "Margen");
        if (d.pageWidth - o.margins.left - o.margins.right < 120 || d.pageHeight - o.margins.top - o.margins.bottom < 180) throw Error("La página no tiene espacio suficiente entre márgenes.");
        if (o.body.ops.length > 4000 || o.body.ops.reduce((n, op) => n + (typeof op.insert === "string" ? op.insert.length : 1), 0) > 100000) throw Error("El cuerpo excede el límite permitido.");
        for (const op of o.body.ops) {
            if (typeof op.insert !== "string" && !(op.insert?.pageBreak === true && Object.keys(op.insert).length === 1)) throw Error("No se admiten imágenes ni HTML en el cuerpo.");
            if (op.attributes?.link && !safeLink(op.attributes.link)) throw Error("Solo se admiten enlaces HTTP/HTTPS sin credenciales.");
        }
        return d;
    };
    const lines = ops => {
        const blocks = []; let runs = [];
        for (const op of ops) {
            if (typeof op.insert !== "string") { if (runs.length) { blocks.push({ runs, attrs: {} }); runs = []; } blocks.push({ pageBreak: true }); continue; }
            const parts = op.insert.split("\n");
            for (let i = 0; i < parts.length; i++) {
                if (parts[i]) runs.push({ text: parts[i], attrs: op.attributes || {} });
                if (i < parts.length - 1) { blocks.push({ runs, attrs: op.attributes || {} }); runs = []; }
            }
        }
        if (runs.length) blocks.push({ runs, attrs: {} });
        let counter = 0;
        for (const b of blocks) { if (b.attrs?.list === "ordered") b.prefix = String(++counter) + "."; else { counter = 0; if (b.attrs?.list === "bullet") b.prefix = "•"; } }
        return blocks;
    };
    const sliceRuns = (runs, start, end) => {
        const result = []; let offset = 0;
        for (const r of runs) { const a = Math.max(start - offset, 0), b = Math.min(end - offset, r.text.length); if (a < b) result.push({ text: r.text.slice(a, b), attrs: r.attrs }); offset += r.text.length; }
        return result;
    };
    const paragraph = (block, runs = block.runs, prefix = block.prefix) => {
        const p = document.createElement("p"), a = block.attrs || {};
        p.style.textAlign = ["left", "center", "right", "justify"].includes(a.align) ? a.align : "left";
        if (a.lineHeight) p.style.lineHeight = String(a.lineHeight);
        p.style.marginTop = Math.min(36, Math.max(0, Number(a.spaceBefore) || 0)) + "pt";
        p.style.marginBottom = Math.min(36, Math.max(0, a.spaceAfter == null ? 8 : Number(a.spaceAfter))) + "pt";
        let target = p;
        if (prefix) { p.classList.add("oficio-list"); p.append(text("span", prefix, "oficio-list-prefix")); target = document.createElement("span"); target.className = "oficio-list-text"; p.append(target); }
        for (const r of runs || []) {
            const attrs = r.attrs || {}, link = attrs.link && safeLink(attrs.link);
            const span = text(link ? "a" : "span", r.text);
            if (attrs.bold) span.style.fontWeight = "bold";
            if (attrs.italic) span.style.fontStyle = "italic";
            if (attrs.underline) span.style.textDecoration = "underline";
            if (link) { span.href = link; span.rel = "noopener noreferrer"; span.target = "_blank"; }
            target.append(span);
        }
        if (!target.textContent) target.append(document.createTextNode("\u00a0"));
        return p;
    };
    const clipboardHtml = ops => {
        const host = document.createElement("div"); let list = null, listKind = null;
        for (const block of lines(ops)) {
            const kind = block.attrs?.list, p = block.pageBreak ? text("p", "\n") : paragraph(block, block.runs, null);
            if (["bullet", "ordered"].includes(kind)) {
                if (!list || listKind !== kind) { list = document.createElement(kind === "bullet" ? "ul" : "ol"); host.append(list); listKind = kind; }
                const li = document.createElement("li"); li.style.cssText = p.style.cssText; li.append(...p.childNodes); list.append(li);
            } else { list = null; listKind = null; host.append(p); }
        }
        return host.innerHTML; // Every node/content/attribute above was constructed using the fixed whitelist.
    };
    const signatureImage = async marker => {
        const width = Number(marker.width) || 300, height = Number(marker.height) || 170;
        const c = new fabric.StaticCanvas(document.createElement("canvas"), { width, height });
        try {
            const objects = await fabric.util.enlivenObjects([{ ...structuredClone(marker), left: width / 2, top: height / 2, originX: "center", originY: "center", angle: 0, scaleX: 1, scaleY: 1 }]);
            c.add(...objects); c.renderAll();
            const img = document.createElement("img"); img.src = c.toDataURL({ format: "png", multiplier: 2 }); img.alt = "Firmante institucional"; img.className = "oficio-signature";
            const display = Math.min(width, 300); img.style.width = display + "pt"; img.style.height = height * display / width + "pt"; return img;
        } finally { await c.dispose(); }
    };
    async function render(prepared, host) {
        const d = validate(prepared.disenoResuelto), o = d.oficio, f = o.fields;
        await DocumentoLayout.ensureFonts([o.fontFamily, ...DocumentoLayout.usedFonts(d.canvas)]);
        if (!DocumentoLayout.hasFont(o.fontFamily)) throw Error("La fuente del oficio no está disponible; no se sustituirá silenciosamente.");
        const owner = host.ownerDocument;
        if (owner !== document) throw Error("El paginador debe ejecutarse en el documento de destino.");
        const oldStyle = document.getElementById("oficioPrintStyle"); oldStyle?.remove();
        const style = document.createElement("style"); style.id = "oficioPrintStyle"; style.textContent = css + `@page { size:${d.pageWidth}pt ${d.pageHeight}pt; margin:0; }`; document.head.append(style);
        host.replaceChildren(); host.classList.add("oficio-pages");
        const m = o.margins, objects = d.canvas.objects || [], logo = objects.find(x => x.data?.kind === "institutionLogo");
        const closing = document.createElement("section"); closing.className = "oficio-close"; closing.append(text("p", f.cierre));
        for (const marker of objects.filter(x => x.data?.kind === "firmante")) closing.append(await signatureImage(marker));
        let qrSource = null;
        if (o.showQr) { const qr = qrcode(0, "M"); qr.addData(unescape(encodeURIComponent(prepared.urlValidacion || "https://example.invalid/vista-previa")), "Byte"); qr.make(); qrSource = qr.createDataURL(8, 32); }
        const pages = []; let content;
        const nextPage = () => {
            if (pages.length >= maxPages) throw Error("El oficio supera 60 páginas.");
            const paper = document.createElement("article"); paper.className = "oficio-paper";
            Object.assign(paper.style, { width: d.pageWidth + "pt", height: d.pageHeight + "pt", padding: `${m.top}pt ${m.right}pt ${m.bottom}pt ${m.left}pt`, fontFamily: o.fontFamily, fontSize: o.fontSize + "pt", lineHeight: String(o.lineHeight) });
            host.append(paper); pages.push(paper);
            const header = document.createElement("header"); header.className = "oficio-header";
            if (o.showLogo && logo?.src?.startsWith("data:image/png;base64,")) { const image = document.createElement("img"); image.src = logo.src; image.alt = "Logo institucional"; header.append(image); }
            header.append(text("div", f.membrete, "oficio-header-text"));
            if (o.headerMode === "all" || pages.length === 1) paper.append(header);
            const footer = document.createElement("footer"); footer.className = "oficio-footer";
            Object.assign(footer.style, { left: m.left + "pt", right: m.right + "pt", bottom: m.bottom + "pt" });
            const footerText = text("div", f.pie, "oficio-footer-text"); footerText.append(text("div", "Página " + pages.length)); footer.append(footerText);
            if (qrSource) { const image = document.createElement("img"); image.src = qrSource; image.alt = "QR de validación"; footer.append(image); }
            paper.append(footer);
            content = document.createElement("main"); content.className = "oficio-content"; paper.insertBefore(content, footer);
            const ptPx = 96 / 72, reservedHeader = header.isConnected ? header.getBoundingClientRect().height + 12 * ptPx : 0;
            const available = (d.pageHeight - m.top - m.bottom) * ptPx - reservedHeader - footer.getBoundingClientRect().height - 12 * ptPx;
            if (available < 100 * ptPx) throw Error("Membrete, pie y márgenes no dejan espacio suficiente para el cuerpo.");
            content.style.height = available + "px";
            return content;
        };
        const fits = node => { content.append(node); const box = node.getBoundingClientRect(); node.__oficioBlockHeight = box.height;
            const good = box.bottom <= content.getBoundingClientRect().bottom + .5; if (!good) node.remove(); return good; };
        nextPage();
        for (const key of ["numero", "lugarFecha", "destinatario", "cargoDestinatario", "institucionDestinatario", "asunto"]) {
            if (!f[key]) continue;
            const p = text("p", key === "asunto" ? "Asunto: " + f[key] : f[key]);
            if (["numero", "lugarFecha"].includes(key)) p.style.textAlign = "right";
            if (["destinatario", "asunto"].includes(key)) p.style.fontWeight = "bold";
            if (!fits(p)) { nextPage(); if (!fits(p)) throw Error("El campo documental excede una página."); }
        }
        for (const block of lines(o.body.ops)) {
            if (block.pageBreak) { if (content.children.length) nextPage(); continue; }
            let p = paragraph(block);
            if (fits(p)) continue;
            // Preserve a normal paragraph as a unit. An oversized paragraph starts in the current remaining area,
            // instead of wasting the complete first page before splitting it.
            if (content.children.length && p.__oficioBlockHeight <= content.getBoundingClientRect().height) { nextPage(); if (fits(p)) continue; }
            const full = block.runs.map(x => x.text).join(""); let offset = 0;
            // Only oversized paragraphs are split. Keep styles and every character.
            while (offset < full.length) {
                let lo = 1, hi = full.length - offset, best = 0;
                while (lo <= hi) { const mid = Math.floor((lo + hi) / 2); const sample = paragraph(block, sliceRuns(block.runs, offset, offset + mid), offset ? null : block.prefix);
                    if (fits(sample)) { best = mid; lo = mid + 1; sample.remove(); } else hi = mid - 1; }
                if (!best) { if (content.children.length) { nextPage(); continue; } throw Error("No hay espacio para una línea de texto."); }
                let end = offset + best;
                if (end < full.length) { const boundary = full.slice(offset, end).search(/\s+\S*$/u); if (boundary > 0) end = offset + boundary + 1; }
                if (end > offset && /[\uD800-\uDBFF]/.test(full[end - 1])) end--;
                if (end <= offset) throw Error("No hay espacio para el texto.");
                p = paragraph(block, sliceRuns(block.runs, offset, end), offset ? null : block.prefix);
                if (!fits(p)) throw Error("No fue posible paginar el párrafo sin recortarlo.");
                offset = end; if (offset < full.length) nextPage();
            }
        }
        if (!fits(closing)) { nextPage(); if (!fits(closing)) throw Error("El bloque de cierre/firma excede una página. Reduce sus dimensiones."); }
        pages.forEach((paper, index) => { const footer = paper.querySelector("footer");
            if ((o.footerMode === "first" && index > 0) || (o.footerMode === "last" && index < pages.length - 1)) footer.style.visibility = "hidden";
            footer.querySelector(".oficio-footer-text div").textContent = `Página ${index + 1} de ${pages.length}`;
        });
        await Promise.all([...host.querySelectorAll("img")].map(img => img.decode()));
        return pages.length;
    }
    const previewWindow = async (prepared, target) => {
        const host = document.createElement("div"); Object.assign(host.style, { position: "absolute", left: "-100000px", top: "0" }); document.body.append(host);
        try {
            const count = await render(prepared, host);
            const copy = host.cloneNode(true); copy.removeAttribute("style");
            target.document.title = "Vista previa de oficio (sin emisión)";
            const style = target.document.createElement("style"); style.textContent = document.getElementById("oficioPrintStyle").textContent;
            target.document.head.append(style); target.document.body.replaceChildren(text("p", "VISTA PREVIA · No es un documento oficial almacenado"), copy);
            return count;
        } finally { host.remove(); }
    };
    window.OficioLayout = Object.freeze({ mode, maxPages, defaults, validate, replace, render, previewWindow, css, safeLink, clipboardHtml });
})();
