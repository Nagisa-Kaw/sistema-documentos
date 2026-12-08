(() => {
    "use strict";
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
                const generated = makeQrDataUrl(validationUrl);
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
        window.DocumentoLayout?.validate(snapshot);
        window.DocumentoLayout?.install(window.fabric);
        updateQrSources(snapshot.canvas?.objects, prepared.urlValidacion);
        const width = Number(snapshot.pageWidth || prepared.anchoPt);
        const height = Number(snapshot.pageHeight || prepared.altoPt);
        await (window.DocumentoLayout ? window.DocumentoLayout.ensureFonts(window.DocumentoLayout.usedFonts(snapshot)) : document.fonts.ready);
        const output = new window.fabric.StaticCanvas(document.createElement("canvas"), { width, height });
        try {
            await output.loadFromJSON(snapshot.canvas);
            window.DocumentoLayout?.applyCanvas(output);
            const checkFonts = objects => { for (const o of objects) {
                if (typeof o.text === "string" && !o.data?.textLayout && window.DocumentoLayout && !window.DocumentoLayout.hasFont(o.fontFamily))
                    throw new Error("Falta una fuente de la plantilla histórica. Revísala en una versión nueva antes de emitir.");
                if (o.getObjects) checkFonts(o.getObjects());
            }};
            checkFonts(output.getObjects());
            // Evitar imágenes enormes/truncadas antes de exportar la página.
            const inspect = objects => { for (const o of objects) {
                if (o.getElement) { const image = o.getElement(); if (image?.naturalWidth && (image.naturalWidth > 8192 || image.naturalHeight > 8192 || image.naturalWidth * image.naturalHeight > 16000000)) throw new Error('Imagen demasiado grande para render oficial.'); }
                if (o.getObjects) inspect(o.getObjects());
            }};
            inspect(output.getObjects());
            output.setDimensions({ width, height });
            output.renderAll();
            const orientation = width > height ? "landscape" : "portrait";
            const pdf = new window.jspdf.jsPDF({ unit: "pt", format: [width, height], orientation, compress: true });
            // Informativo: la BD y la preparación del servidor siguen siendo la autoridad.
            pdf.setProperties({ title: prepared.folio || "Documento institucional", creator: "SistemaDocumentos" });
            const image = output.toDataURL({ format: "png", multiplier: 3 });
            pdf.addImage(image, "PNG", 0, 0, width, height, undefined, "FAST");
            return pdf.output("datauristring").split(",")[1];
        } finally {
            await output.dispose();
        }
    };
    window.DocumentoRenderer = Object.freeze({ renderPdf });
})();
