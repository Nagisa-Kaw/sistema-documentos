// Layout opt-in compartido por editor, preview y Chromium oficial. Sin red ni evaluación de datos.
(() => {
    "use strict";
    const mmToPt = mm => Math.round(mm * 72 / 25.4 * 10000) / 10000;
    const ptToMm = pt => pt * 25.4 / 72;
    const formats = Object.freeze({
        letter: { label: "Carta", width: 612, height: 792 },
        a4: { label: "A4", width: 595.28, height: 841.89 },
        oficio: { label: "Oficio (216 × 340 mm)", width: mmToPt(216), height: mmToPt(340) }
    });
    const finite = (value, min, max, label) => {
        if (typeof value !== "number" || !Number.isFinite(value) || value < min || value > max)
            throw Error(`${label}: usa un valor entre ${min} y ${max}.`);
        return value;
    };
    const validate = snapshot => {
        if (!snapshot?.canvas || !Array.isArray(snapshot.canvas.objects)) throw Error("El JSON no contiene un diseño válido.");
        finite(snapshot.pageWidth, 72, 2000, "Ancho de hoja (pt)");
        finite(snapshot.pageHeight, 72, 2000, "Alto de hoja (pt)");
        if (snapshot.gridSize !== undefined) finite(snapshot.gridSize, 5, 100, "Espaciado de cuadrícula (pt)");
        let count = 0;
        const walk = (objects, depth = 0) => {
            if (depth > 32) throw Error("La plantilla tiene demasiados grupos anidados.");
            for (const o of objects) {
                if (!o || ++count > 1000) throw Error("La plantilla contiene demasiados elementos.");
                for (const key of ["left", "top", "width", "height", "scaleX", "scaleY", "angle"])
                    if (o[key] !== undefined) finite(o[key], -100000, 100000, key);
                if (o.fontSize !== undefined) finite(o.fontSize, 1, 400, "Tamaño de fuente");
                if (o.lineHeight !== undefined) finite(o.lineHeight, .5, 3, "Interlineado");
                if (o.charSpacing !== undefined) finite(o.charSpacing, -100, 1000, "Espaciado");
                if (o.opacity !== undefined) finite(o.opacity, 0, 1, "Opacidad");
                const p = o.data?.textLayout;
                if (p) {
                    finite(p.baseFontSize, 1, 160, "Tamaño base");
                    finite(p.boxWidth, 1, 2000, "Ancho de texto");
                    finite(p.boxHeight, 1, 2000, "Alto de texto");
                    finite(p.minFontSize, 1, p.baseFontSize, "Tamaño mínimo");
                    if (!["normal", "uppercase", "lowercase"].includes(p.textTransform)) throw Error("Transformación de texto inválida.");
                    if (!["Arial", "Times New Roman"].includes(p.fontFamily)) throw Error("Fuente no admitida.");
                    if (!["left", "center", "right", "justify"].includes(p.textAlign)) throw Error("Alineación de texto inválida.");
                    if (typeof p.autoFit !== "boolean" || typeof p.autoCenter !== "boolean") throw Error("Ajuste de texto inválido.");
                    if (typeof p.sourceText !== "string" || p.sourceText.length > 20000) throw Error("Contenido de texto inválido.");
                }
                if (o.objects) { if (!Array.isArray(o.objects)) throw Error("Grupo inválido."); walk(o.objects, depth + 1); }
            }
        };
        walk(snapshot.canvas.objects);
        return snapshot;
    };
    const installed = new Map();
    const hasFont = font => {
        if (installed.has(font)) return installed.get(font);
        const c = document.createElement("canvas").getContext("2d"), sample = "WWmMiIlL0123456789 áéñ";
        const found = ["monospace", "serif", "sans-serif"].some(base => {
            c.font = `32px ${base}`; const w = c.measureText(sample).width;
            c.font = `32px "${font}",${base}`; return Math.abs(c.measureText(sample).width - w) > .01;
        });
        installed.set(font, found); return found;
    };
    // Fallback explícito solo para texto nuevo opt-in; la familia original se conserva en el JSON.
    const resolveFont = font => hasFont(font) ? font : font === "Times New Roman" ? "serif" : "sans-serif";
    const applyText = o => {
        const p = o?.data?.textLayout;
        if (!p || !o.initDimensions || o.__layoutBusy) return;
        o.__layoutBusy = true;
        try {
            const source = p.sourceText;
            o.text = p.textTransform === "uppercase" ? source.toLocaleUpperCase("es-MX")
                : p.textTransform === "lowercase" ? source.toLocaleLowerCase("es-MX") : source;
            const original = o.__naturalDimensions || o.initDimensions;
            const configuredFont = p.fontFamily || o.fontFamily || "Arial";
            o.fontFamily = resolveFont(configuredFont);
            o.textAlign = p.autoCenter ? "center" : (p.textAlign || o.textAlign);
            const measure = size => {
                o.fontSize = size; o.width = p.boxWidth; original.call(o);
                return o.height <= p.boxHeight + .01 && o.width <= p.boxWidth + .01;
            };
            let size = p.baseFontSize;
            if (p.autoFit && !measure(size)) {
                let low = p.minFontSize, high = size;
                if (measure(low)) {
                    for (let i = 0; i < 14; i++) { const mid = (low + high) / 2; if (measure(mid)) low = mid; else high = mid; }
                    size = Math.floor(low * 100) / 100;
                } else size = low;
            }
            const fits = measure(size);
            o.__textContentHeight = o.height;
            o.__textOverflow = !fits;
            o.width = p.boxWidth; o.height = p.boxHeight;
            // La caja fija es de layout, no un clip. No ocultar el exceso en la caché de Fabric.
            o.objectCaching = false;
            for (let parent = o.group; parent; parent = parent.group) { parent.objectCaching = false; parent.dirty = true; }
            o.dirty = true;
            o.setCoords?.();
        } finally { o.__layoutBusy = false; }
    };
    const install = fabric => {
        const proto = fabric?.Textbox?.prototype;
        if (!proto || proto.__naturalDimensions) return;
        proto.__naturalDimensions = proto.initDimensions;
        const topOffset = proto._getTopOffset;
        const serialize = proto.toObject;
        proto.toObject = function (properties) {
            const result = serialize.call(this, properties);
            const p = this.data?.textLayout;
            if (p) { result.text = p.sourceText; result.fontSize = p.baseFontSize; result.fontFamily = p.fontFamily; }
            return result;
        };
        proto.initDimensions = function () {
            if (this.data?.textLayout && !this.__layoutBusy) applyText(this);
            else this.__naturalDimensions();
        };
        proto._getTopOffset = function () {
            const p = this.data?.textLayout;
            return p ? -this.height / 2 + (p.autoCenter && !this.__textOverflow ? Math.max(0, (this.height - this.__textContentHeight) / 2) : 0)
                : topOffset.call(this);
        };
    };
    const applyCanvas = canvas => {
        const walk = objects => { for (const o of objects) { applyText(o); if (o.getObjects) walk(o.getObjects()); } };
        walk(canvas.getObjects());
    };
    const enableText = o => {
        if (!o.data?.textLayout) o.set("data", { ...o.data, textLayout: {
            sourceText: o.text || "", baseFontSize: o.fontSize, minFontSize: Math.min(10, o.fontSize),
            boxWidth: o.width, boxHeight: o.height, autoFit: false, autoCenter: false,
            textTransform: "normal", fontFamily: o.fontFamily, textAlign: o.textAlign
        } });
        return o.data.textLayout;
    };
    window.DocumentoLayout = Object.freeze({ mmToPt, ptToMm, formats, finite, validate, hasFont, resolveFont, applyText, applyCanvas, enableText, install });
    install(window.fabric);
})();
