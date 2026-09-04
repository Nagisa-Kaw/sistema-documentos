(() => {
    const initializeEditor = () => {
        const root = document.getElementById("templateEditor");

        if (!root) {
            return;
        }

        const statusElement = document.getElementById("templateEditorStatus");

        const showStatus = (message, type = "info") => {
            statusElement.textContent = message;
            statusElement.className = `template-editor-status is-${type}`;
        };

        if (!window.fabric?.Canvas) {
            root.classList.add("template-editor-unavailable");
            showStatus("No se pudo cargar el editor visual. Revisa tu conexión e intenta actualizar la página.", "error");
            return;
        }

        const { fabric } = window;
        const canvasElement = document.getElementById("templateCanvas");
        const viewport = document.getElementById("templateCanvasViewport");
        const formatSelect = document.getElementById("paperFormat");
        const orientationSelect = document.getElementById("paperOrientation");
        const paperSummary = document.getElementById("paperSummary");
        const zoomValue = document.getElementById("zoomValue");
        const undoButton = document.getElementById("undoTemplate");
        const redoButton = document.getElementById("redoTemplate");
        const duplicateButton = document.getElementById("duplicateSelection");
        const deleteButton = document.getElementById("deleteSelection");
        const imageUpload = document.getElementById("imageUpload");
        const backgroundUpload = document.getElementById("backgroundUpload");
        const selectedElementLabel = document.getElementById("selectedElementLabel");
        const propertiesEmpty = document.getElementById("propertiesEmpty");
        const textProperties = document.getElementById("textProperties");
        const previewImage = document.getElementById("templatePreviewImage");

        const propertyFields = {
            x: document.getElementById("propertyX"),
            y: document.getElementById("propertyY"),
            width: document.getElementById("propertyWidth"),
            height: document.getElementById("propertyHeight"),
            rotation: document.getElementById("propertyRotation"),
            text: document.getElementById("propertyText"),
            fontSize: document.getElementById("propertyFontSize"),
            color: document.getElementById("propertyColor")
        };

        const paperFormats = {
            letter: {
                label: "Carta",
                width: 612,
                height: 792,
                dimensions: "8.5 × 11 pulg."
            },
            a4: {
                label: "A4",
                width: 595.28,
                height: 841.89,
                dimensions: "210 × 297 mm"
            }
        };

        const storageKey = root.dataset.storageKey || "sistema-documentos.editor-plantillas.v1";
        const maximumHistoryEntries = 25;
        let elementSequence = 0;

        const state = {
            format: "letter",
            orientation: "portrait",
            zoom: 0.72,
            pageWidth: paperFormats.letter.width,
            pageHeight: paperFormats.letter.height,
            history: [],
            historyIndex: -1,
            historyTimer: null,
            isRestoring: false,
            backgroundObject: null
        };

        const canvas = new fabric.Canvas(canvasElement, {
            backgroundColor: "#ffffff",
            preserveObjectStacking: true,
            selection: true,
            stopContextMenu: true
        });

        const clamp = (value, minimum, maximum) => Math.min(Math.max(value, minimum), maximum);
        const roundValue = (value) => Math.round(Number(value) || 0);
        const hasType = (object, types) => {
            const currentType = String(object?.type || "").toLowerCase();
            return types.some((type) => currentType === type.toLowerCase() || object?.isType?.(type));
        };
        const isTextObject = (object) => Boolean(
            (fabric.IText && object instanceof fabric.IText) ||
            (fabric.FabricText && object instanceof fabric.FabricText) ||
            (fabric.Textbox && object instanceof fabric.Textbox) ||
            hasType(object, ["IText", "i-text", "Text", "text", "Textbox", "textbox"])
        );
        const isActiveSelection = (object) => hasType(object, ["ActiveSelection", "activeSelection", "active-selection"]);
        const isTypingTarget = (target) => ["INPUT", "TEXTAREA", "SELECT"].includes(target?.tagName);

        const getSelectedObject = () => {
            const object = canvas.getActiveObject();
            return object && !object.isBackground ? object : null;
        };

        const updatePaperSummary = () => {
            const paper = paperFormats[state.format];
            const orientationLabel = state.orientation === "portrait" ? "Vertical" : "Horizontal";
            paperSummary.textContent = `${paper.label} · ${orientationLabel} · ${paper.dimensions}`;
        };

        const resizeBackground = () => {
            const background = state.backgroundObject;

            if (!background || !canvas.getObjects().includes(background)) {
                state.backgroundObject = null;
                return;
            }

            const originalWidth = background.width || state.pageWidth;
            const originalHeight = background.height || state.pageHeight;
            const scale = Math.max(state.pageWidth / originalWidth, state.pageHeight / originalHeight);

            background.set({
                left: state.pageWidth / 2,
                top: state.pageHeight / 2,
                originX: "center",
                originY: "center",
                scaleX: scale,
                scaleY: scale
            });
        };

        const applyCanvasViewport = () => {
            canvas.setDimensions({
                width: Math.round(state.pageWidth * state.zoom),
                height: Math.round(state.pageHeight * state.zoom)
            });
            canvas.setZoom(state.zoom);
            canvas.calcOffset();
            canvas.requestRenderAll();
            zoomValue.textContent = `${Math.round(state.zoom * 100)}%`;
        };

        const applyPageSize = () => {
            const paper = paperFormats[state.format];
            const isPortrait = state.orientation === "portrait";

            state.pageWidth = isPortrait ? paper.width : paper.height;
            state.pageHeight = isPortrait ? paper.height : paper.width;
            updatePaperSummary();
            resizeBackground();
            applyCanvasViewport();
        };

        const fitCanvas = () => {
            const availableWidth = Math.max(260, viewport.clientWidth - 52);
            const availableHeight = Math.max(330, viewport.clientHeight - 52);
            const fitZoom = Math.min(1, availableWidth / state.pageWidth, availableHeight / state.pageHeight);

            state.zoom = clamp(fitZoom, 0.35, 1.5);
            applyCanvasViewport();
        };

        const assignObjectMetadata = (object, kind) => {
            elementSequence += 1;
            object.set({
                id: `element-${Date.now()}-${elementSequence}`,
                data: {
                    ...(object.data || {}),
                    kind
                }
            });

            return object;
        };

        const lockBackground = (object) => {
            object.set({
                isBackground: true,
                selectable: false,
                evented: false,
                hasControls: false,
                hasBorders: false,
                lockMovementX: true,
                lockMovementY: true,
                lockScalingX: true,
                lockScalingY: true,
                lockRotation: true,
                hoverCursor: "default"
            });
        };

        const sendObjectToBack = (object) => {
            if (typeof canvas.sendObjectToBack === "function") {
                canvas.sendObjectToBack(object);
                return;
            }

            if (typeof canvas.sendToBack === "function") {
                canvas.sendToBack(object);
            }
        };

        const createSnapshot = () => JSON.stringify({
            schemaVersion: 1,
            format: state.format,
            orientation: state.orientation,
            canvas: canvas.toJSON(["id", "data", "isBackground"])
        });

        const updateHistoryControls = () => {
            undoButton.disabled = state.historyIndex <= 0;
            redoButton.disabled = state.historyIndex < 0 || state.historyIndex >= state.history.length - 1;
        };

        const recordHistory = () => {
            if (state.isRestoring) {
                return;
            }

            const snapshot = createSnapshot();

            if (state.history[state.historyIndex] === snapshot) {
                return;
            }

            state.history = state.history.slice(0, state.historyIndex + 1);
            state.history.push(snapshot);

            if (state.history.length > maximumHistoryEntries) {
                state.history.shift();
            }

            state.historyIndex = state.history.length - 1;
            updateHistoryControls();
        };

        const scheduleHistory = () => {
            if (state.isRestoring) {
                return;
            }

            window.clearTimeout(state.historyTimer);
            state.historyTimer = window.setTimeout(() => {
                state.historyTimer = null;
                recordHistory();
            }, 220);
        };

        const flushPendingHistory = () => {
            if (state.historyTimer === null) {
                return;
            }

            window.clearTimeout(state.historyTimer);
            state.historyTimer = null;
            recordHistory();
        };

        const setFieldsDisabled = (disabled, includeTextFields = true) => {
            [propertyFields.x, propertyFields.y, propertyFields.width, propertyFields.height, propertyFields.rotation]
                .forEach((field) => {
                    field.disabled = disabled;
                });

            if (includeTextFields) {
                [propertyFields.text, propertyFields.fontSize, propertyFields.color].forEach((field) => {
                    field.disabled = disabled;
                });
            }
        };

        const updateProperties = () => {
            const selected = getSelectedObject();
            const selectedIsText = isTextObject(selected);
            const hasSingleObject = Boolean(selected && !isActiveSelection(selected));

            duplicateButton.disabled = !selected;
            deleteButton.disabled = !selected;
            propertiesEmpty.hidden = hasSingleObject;
            textProperties.hidden = !selectedIsText || !hasSingleObject;

            if (!hasSingleObject) {
                selectedElementLabel.textContent = selected ? "Hay varios elementos seleccionados." : "Selecciona un elemento del lienzo.";
                setFieldsDisabled(true);
                return;
            }

            selectedElementLabel.textContent = selectedIsText
                ? "Texto seleccionado"
                : selected.data?.kind === "image" ? "Imagen seleccionada" : "Elemento seleccionado";

            setFieldsDisabled(false);

            if (!selectedIsText) {
                [propertyFields.text, propertyFields.fontSize, propertyFields.color].forEach((field) => {
                    field.disabled = true;
                });
            }
            propertyFields.x.value = roundValue(selected.left);
            propertyFields.y.value = roundValue(selected.top);
            propertyFields.width.value = roundValue(selected.getScaledWidth());
            propertyFields.height.value = roundValue(selected.getScaledHeight());
            propertyFields.rotation.value = roundValue(selected.angle);

            if (selectedIsText) {
                propertyFields.text.value = selected.text || "";
                propertyFields.fontSize.value = roundValue(selected.fontSize || 16);
                propertyFields.color.value = normalizeColor(selected.fill, "#1f2937");
            }
        };

        const normalizeColor = (value, fallback) => {
            if (typeof value !== "string") {
                return fallback;
            }

            const shortHex = /^#([0-9a-f]{3})$/i.exec(value);
            const longHex = /^#([0-9a-f]{6})$/i.exec(value);

            if (longHex) {
                return value;
            }

            if (shortHex) {
                return `#${shortHex[1].split("").map((character) => character + character).join("")}`;
            }

            return fallback;
        };

        const renderSelectedObject = () => {
            getSelectedObject()?.setCoords();
            canvas.requestRenderAll();
            updateProperties();
            scheduleHistory();
        };

        const getNextElementPosition = (verticalRatio = 0.32) => {
            const existingElements = canvas.getObjects().filter((object) => !object.isBackground).length;
            const offset = (existingElements % 6) * 24;

            return {
                left: state.pageWidth / 2 + offset,
                top: state.pageHeight * verticalRatio + offset
            };
        };

        const addText = (content, kind = "text") => {
            const position = getNextElementPosition();
            const text = assignObjectMetadata(new fabric.IText(content, {
                left: position.left,
                top: position.top,
                originX: "center",
                originY: "center",
                fontFamily: "Arial",
                fontSize: kind === "variable" ? 26 : 30,
                fontWeight: kind === "variable" ? "700" : "400",
                fill: kind === "variable" ? "#2563eb" : "#1f2937",
                padding: 6,
                cornerColor: "#2563eb",
                cornerStrokeColor: "#1d4ed8",
                transparentCorners: false
            }), kind);

            canvas.add(text);
            canvas.setActiveObject(text);
            canvas.requestRenderAll();
            updateProperties();
            showStatus(kind === "variable" ? "Variable agregada al lienzo." : "Texto agregado al lienzo.", "success");
        };

        const readFileAsDataUrl = (file) => new Promise((resolve, reject) => {
            const reader = new FileReader();
            reader.onload = () => resolve(reader.result);
            reader.onerror = () => reject(new Error("No fue posible leer la imagen seleccionada."));
            reader.readAsDataURL(file);
        });

        const imageFromUrl = async (url) => {
            if (fabric.FabricImage?.fromURL) {
                return fabric.FabricImage.fromURL(url);
            }

            if (fabric.Image?.fromURL) {
                return fabric.Image.fromURL(url);
            }

            throw new Error("La versión del editor no permite cargar imágenes.");
        };

        const addImage = async (file) => {
            if (!file) {
                return;
            }

            try {
                showStatus("Agregando la imagen al lienzo…");
                const image = await imageFromUrl(await readFileAsDataUrl(file));
                const originalWidth = image.width || state.pageWidth * 0.5;
                const originalHeight = image.height || state.pageHeight * 0.35;
                const scale = Math.min(1, (state.pageWidth * 0.62) / originalWidth, (state.pageHeight * 0.48) / originalHeight);

                assignObjectMetadata(image, "image");
                const position = getNextElementPosition(0.48);
                image.set({
                    left: position.left,
                    top: position.top,
                    originX: "center",
                    originY: "center",
                    scaleX: scale,
                    scaleY: scale,
                    cornerColor: "#2563eb",
                    cornerStrokeColor: "#1d4ed8",
                    transparentCorners: false
                });

                canvas.add(image);
                canvas.setActiveObject(image);
                canvas.requestRenderAll();
                updateProperties();
                showStatus("Imagen agregada al lienzo.", "success");
            } catch (error) {
                showStatus(error.message || "No fue posible agregar la imagen.", "error");
            }
        };

        const setBackground = async (file) => {
            if (!file) {
                return;
            }

            try {
                showStatus("Aplicando la imagen de fondo…");
                const background = await imageFromUrl(await readFileAsDataUrl(file));

                if (state.backgroundObject && canvas.getObjects().includes(state.backgroundObject)) {
                    canvas.remove(state.backgroundObject);
                }

                assignObjectMetadata(background, "background");
                lockBackground(background);
                state.backgroundObject = background;
                canvas.add(background);
                resizeBackground();
                sendObjectToBack(background);
                canvas.discardActiveObject();
                canvas.requestRenderAll();
                updateProperties();
                showStatus("Fondo actualizado. Puedes seguir agregando elementos encima.", "success");
            } catch (error) {
                showStatus(error.message || "No fue posible aplicar el fondo.", "error");
            }
        };

        const deleteSelection = () => {
            const selected = getSelectedObject();

            if (!selected) {
                return;
            }

            if (isActiveSelection(selected)) {
                [...selected.getObjects()].forEach((object) => canvas.remove(object));
            } else {
                canvas.remove(selected);
            }

            canvas.discardActiveObject();
            canvas.requestRenderAll();
            updateProperties();
            showStatus("Elemento eliminado del lienzo.", "success");
        };

        const duplicateSelection = async () => {
            const selected = getSelectedObject();

            if (!selected) {
                return;
            }

            try {
                const duplicate = await selected.clone();
                assignObjectMetadata(duplicate, selected.data?.kind || "element");
                duplicate.set({
                    left: (selected.left || 0) + 22,
                    top: (selected.top || 0) + 22
                });

                canvas.add(duplicate);
                canvas.setActiveObject(duplicate);
                canvas.requestRenderAll();
                updateProperties();
                showStatus("Elemento duplicado.", "success");
            } catch (error) {
                showStatus("No fue posible duplicar el elemento seleccionado.", "error");
            }
        };

        const restoreSnapshot = async (snapshotText) => {
            const snapshot = JSON.parse(snapshotText);
            state.isRestoring = true;

            try {
                state.format = paperFormats[snapshot.format] ? snapshot.format : "letter";
                state.orientation = snapshot.orientation === "landscape" ? "landscape" : "portrait";
                formatSelect.value = state.format;
                orientationSelect.value = state.orientation;
                applyPageSize();
                await canvas.loadFromJSON(snapshot.canvas || {});

                state.backgroundObject = canvas.getObjects().find((object) => object.isBackground) || null;

                if (state.backgroundObject) {
                    lockBackground(state.backgroundObject);
                    resizeBackground();
                    sendObjectToBack(state.backgroundObject);
                }

                canvas.discardActiveObject();
                canvas.requestRenderAll();
            } finally {
                state.isRestoring = false;
                updateProperties();
            }
        };

        const moveHistory = async (direction) => {
            flushPendingHistory();
            const nextIndex = state.historyIndex + direction;

            if (nextIndex < 0 || nextIndex >= state.history.length) {
                return;
            }

            window.clearTimeout(state.historyTimer);
            state.historyIndex = nextIndex;
            await restoreSnapshot(state.history[state.historyIndex]);
            updateHistoryControls();
            showStatus(direction < 0 ? "Cambio deshecho." : "Cambio rehecho.", "success");
        };

        const saveTemplate = () => {
            try {
                const payload = {
                    schemaVersion: 1,
                    savedAt: new Date().toISOString(),
                    snapshot: JSON.parse(createSnapshot())
                };

                window.localStorage.setItem(storageKey, JSON.stringify(payload));
                showStatus("Plantilla guardada temporalmente en este navegador.", "success");
            } catch (error) {
                showStatus("No fue posible guardar. Las imágenes muy pesadas pueden exceder el espacio local del navegador.", "error");
            }
        };

        const showPreview = () => {
            const activeObject = canvas.getActiveObject();
            canvas.discardActiveObject();
            canvas.requestRenderAll();

            previewImage.src = canvas.toDataURL({
                format: "png",
                multiplier: Math.max(1, 2 / state.zoom)
            });

            if (activeObject) {
                canvas.setActiveObject(activeObject);
                canvas.requestRenderAll();
            }

            if (window.bootstrap) {
                const modalElement = document.getElementById("templatePreviewModal");
                window.bootstrap.Modal.getOrCreateInstance(modalElement).show();
            }
        };

        const bindNumericProperty = (field, updateObject) => {
            field.addEventListener("input", () => {
                const selected = getSelectedObject();
                const value = Number(field.value);

                if (!selected || isActiveSelection(selected) || Number.isNaN(value)) {
                    return;
                }

                updateObject(selected, value);
                renderSelectedObject();
            });
        };

        bindNumericProperty(propertyFields.x, (object, value) => object.set("left", value));
        bindNumericProperty(propertyFields.y, (object, value) => object.set("top", value));
        bindNumericProperty(propertyFields.width, (object, value) => {
            if (object.width) {
                object.set("scaleX", Math.max(1, value) / object.width);
            }
        });
        bindNumericProperty(propertyFields.height, (object, value) => {
            if (object.height) {
                object.set("scaleY", Math.max(1, value) / object.height);
            }
        });
        bindNumericProperty(propertyFields.rotation, (object, value) => object.set("angle", value));
        bindNumericProperty(propertyFields.fontSize, (object, value) => {
            if (isTextObject(object)) {
                object.set("fontSize", clamp(value, 8, 160));
            }
        });

        propertyFields.text.addEventListener("input", () => {
            const selected = getSelectedObject();

            if (!isTextObject(selected)) {
                return;
            }

            selected.set("text", propertyFields.text.value);
            renderSelectedObject();
        });

        propertyFields.color.addEventListener("input", () => {
            const selected = getSelectedObject();

            if (!isTextObject(selected)) {
                return;
            }

            selected.set("fill", propertyFields.color.value);
            renderSelectedObject();
        });

        canvas.on({
            "selection:created": updateProperties,
            "selection:updated": updateProperties,
            "selection:cleared": updateProperties,
            "object:added": scheduleHistory,
            "object:modified": () => {
                updateProperties();
                scheduleHistory();
            },
            "object:removed": scheduleHistory,
            "text:changed": () => {
                updateProperties();
                scheduleHistory();
            }
        });

        document.querySelectorAll("[data-editor-action]").forEach((button) => {
            button.addEventListener("click", () => {
                const action = button.dataset.editorAction;

                if (action === "add-text") {
                    addText("Texto de ejemplo");
                }

                if (action === "add-image") {
                    imageUpload.click();
                }

                if (action === "set-background") {
                    backgroundUpload.click();
                }
            });
        });

        document.querySelectorAll(".template-variable-button").forEach((button) => {
            button.addEventListener("click", () => addText(button.dataset.variable || "{{VARIABLE}}", "variable"));
        });

        imageUpload.addEventListener("change", async () => {
            const [file] = imageUpload.files;
            await addImage(file);
            imageUpload.value = "";
        });

        backgroundUpload.addEventListener("change", async () => {
            const [file] = backgroundUpload.files;
            await setBackground(file);
            backgroundUpload.value = "";
        });

        formatSelect.addEventListener("change", () => {
            state.format = formatSelect.value;
            applyPageSize();
            scheduleHistory();
            showStatus("Formato de hoja actualizado.", "success");
        });

        orientationSelect.addEventListener("change", () => {
            state.orientation = orientationSelect.value;
            applyPageSize();
            scheduleHistory();
            showStatus("Orientación de hoja actualizada.", "success");
        });

        document.getElementById("zoomIn").addEventListener("click", () => {
            state.zoom = clamp(state.zoom + 0.1, 0.35, 1.5);
            applyCanvasViewport();
        });

        document.getElementById("zoomOut").addEventListener("click", () => {
            state.zoom = clamp(state.zoom - 0.1, 0.35, 1.5);
            applyCanvasViewport();
        });

        document.getElementById("fitCanvas").addEventListener("click", fitCanvas);
        document.getElementById("saveTemplate").addEventListener("click", saveTemplate);
        document.getElementById("previewTemplate").addEventListener("click", showPreview);
        undoButton.addEventListener("click", () => moveHistory(-1));
        redoButton.addEventListener("click", () => moveHistory(1));
        duplicateButton.addEventListener("click", duplicateSelection);
        deleteButton.addEventListener("click", deleteSelection);

        document.addEventListener("keydown", (event) => {
            if (isTypingTarget(event.target)) {
                return;
            }

            const key = event.key.toLowerCase();
            const usesModifier = event.ctrlKey || event.metaKey;

            if (usesModifier && key === "z") {
                event.preventDefault();
                moveHistory(event.shiftKey ? 1 : -1);
            }

            if (usesModifier && key === "y") {
                event.preventDefault();
                moveHistory(1);
            }

            if (event.key === "Delete" || event.key === "Backspace") {
                if (getSelectedObject()) {
                    event.preventDefault();
                    deleteSelection();
                }
            }
        });

        window.addEventListener("resize", () => {
            window.clearTimeout(state.resizeTimer);
            state.resizeTimer = window.setTimeout(fitCanvas, 120);
        });

        const restoreSavedTemplate = async () => {
            try {
                const savedTemplate = window.localStorage.getItem(storageKey);

                if (!savedTemplate) {
                    recordHistory();
                    showStatus("Editor listo. Agrega un texto, una variable o una imagen para comenzar.", "success");
                    return;
                }

                const savedData = JSON.parse(savedTemplate);
                const snapshot = savedData.snapshot || savedData;
                await restoreSnapshot(JSON.stringify(snapshot));
                state.history = [createSnapshot()];
                state.historyIndex = 0;
                updateHistoryControls();
                showStatus("Se recuperó la última plantilla guardada en este navegador.", "success");
            } catch (error) {
                state.history = [];
                state.historyIndex = -1;
                recordHistory();
                showStatus("No fue posible recuperar el guardado anterior. Se inició un lienzo nuevo.", "error");
            }
        };

        applyPageSize();
        updateProperties();
        window.requestAnimationFrame(fitCanvas);
        restoreSavedTemplate();
    };

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", initializeEditor);
    } else {
        initializeEditor();
    }
})();
