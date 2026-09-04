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
        const layersList = document.getElementById("layersList");
        const layersEmpty = document.getElementById("layersEmpty");
        const layersCount = document.getElementById("layersCount");
        const layerActionButtons = {
            bringToFront: document.getElementById("bringToFront"),
            bringForward: document.getElementById("bringForward"),
            sendBackward: document.getElementById("sendBackward"),
            sendToBack: document.getElementById("sendToBack"),
            toggleLock: document.getElementById("toggleLock")
        };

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
            isNavigatingHistory: false,
            backgroundObject: null,
            nextPlacementIndex: 0,
            placementDirectionX: 1,
            placementDirectionY: 1,
            lastPlacement: null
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
            return canvas.getActiveObject() || null;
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

        const setObjectData = (object, values) => {
            object.set("data", {
                ...(object.data || {}),
                ...values
            });
        };

        const isObjectHidden = (object) => Boolean(object?.data?.hidden);
        const isObjectLocked = (object) => Boolean(object?.isBackground || object?.data?.locked);

        const assignObjectMetadata = (object, kind) => {
            elementSequence += 1;
            object.set({
                id: `element-${Date.now()}-${elementSequence}`,
                data: {
                    ...(object.data || {}),
                    kind,
                    locked: Boolean(object.data?.locked),
                    hidden: Boolean(object.data?.hidden)
                }
            });

            return object;
        };

        const lockBackground = (object) => {
            if (!object) {
                return;
            }

            const hidden = isObjectHidden(object);
            setObjectData(object, { kind: "background", locked: true });
            object.set({
                isBackground: true,
                visible: !hidden,
                selectable: !hidden,
                evented: !hidden,
                hasControls: false,
                hasBorders: !hidden,
                lockMovementX: true,
                lockMovementY: true,
                lockScalingX: true,
                lockScalingY: true,
                lockRotation: true,
                hoverCursor: "default"
            });
            object.setCoords();
        };

        const setObjectLocked = (object, locked) => {
            if (!object) {
                return;
            }

            if (object.isBackground) {
                lockBackground(object);
                return;
            }

            const hidden = isObjectHidden(object);
            const shouldLock = Boolean(locked);
            setObjectData(object, { locked: shouldLock });
            object.set({
                visible: !hidden,
                selectable: !hidden,
                evented: !hidden,
                hasControls: !hidden && !shouldLock,
                hasBorders: !hidden,
                lockMovementX: shouldLock,
                lockMovementY: shouldLock,
                lockScalingX: shouldLock,
                lockScalingY: shouldLock,
                lockRotation: shouldLock,
                editable: !shouldLock,
                hoverCursor: shouldLock ? "default" : "move"
            });

            if (shouldLock && object.isEditing) {
                object.exitEditing?.();
            }

            object.setCoords();
        };

        const setObjectVisibility = (object, visible) => {
            if (!object) {
                return;
            }

            setObjectData(object, { hidden: !visible });

            if (object.isBackground) {
                lockBackground(object);
                return;
            }

            setObjectLocked(object, isObjectLocked(object));
        };

        const moveObjectTo = (object, targetIndex) => {
            const objects = canvas.getObjects();
            const currentIndex = objects.indexOf(object);

            if (currentIndex < 0) {
                return false;
            }

            const safeIndex = clamp(targetIndex, 0, objects.length - 1);

            if (currentIndex === safeIndex) {
                return false;
            }

            if (typeof canvas.moveObjectTo === "function") {
                canvas.moveObjectTo(object, safeIndex);
                return true;
            }

            if (Array.isArray(canvas._objects)) {
                canvas._objects.splice(currentIndex, 1);
                canvas._objects.splice(safeIndex, 0, object);
                return true;
            }

            return false;
        };

        const sendObjectToBack = (object) => moveObjectTo(object, 0);

        const createSnapshot = () => JSON.stringify({
            schemaVersion: 3,
            format: state.format,
            orientation: state.orientation,
            canvas: canvas.toJSON(["id", "data", "isBackground"]),
            objectMetadata: canvas.getObjects().map((object) => ({
                id: object.id,
                kind: inferObjectKind(object),
                locked: isObjectLocked(object),
                hidden: isObjectHidden(object),
                isBackground: Boolean(object.isBackground)
            }))
        });

        const updateHistoryControls = () => {
            undoButton.disabled = state.isNavigatingHistory || state.historyIndex <= 0;
            redoButton.disabled = state.isNavigatingHistory || state.historyIndex < 0 || state.historyIndex >= state.history.length - 1;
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

        const inferObjectKind = (object) => {
            if (object?.data?.kind) {
                return object.data.kind;
            }

            if (object?.isBackground) {
                return "background";
            }

            if (isTextObject(object)) {
                return /^\{\{[^}]+\}\}$/.test(object.text?.trim() || "") ? "variable" : "text";
            }

            return hasType(object, ["Image", "image"]) ? "image" : "element";
        };

        const getLayerName = (object) => {
            if (object?.isBackground) {
                return "Fondo";
            }

            const kind = inferObjectKind(object);

            if (kind === "variable") {
                return object.text?.trim() || "{{VARIABLE}}";
            }

            if (kind === "image") {
                return "Imagen";
            }

            return isTextObject(object) ? "Texto" : "Elemento";
        };

        const getLayerIcon = (object) => {
            if (object?.isBackground) {
                return "fa-panorama";
            }

            const kind = inferObjectKind(object);

            if (kind === "image") {
                return "fa-image";
            }

            return kind === "variable" ? "fa-code" : "fa-font";
        };

        const isLayerSelected = (object) => {
            const selected = getSelectedObject();

            return selected === object || Boolean(
                isActiveSelection(selected) && selected.getObjects?.().includes(object)
            );
        };

        const updateLayerActionButtons = () => {
            const selected = getSelectedObject();
            const hasSingleObject = Boolean(selected && !isActiveSelection(selected));
            const canOrder = hasSingleObject && !selected.isBackground;
            const objects = canvas.getObjects();
            const selectedIndex = objects.indexOf(selected);
            const minimumIndex = state.backgroundObject && objects.includes(state.backgroundObject) ? 1 : 0;

            layerActionButtons.bringToFront.disabled = !canOrder || selectedIndex >= objects.length - 1;
            layerActionButtons.bringForward.disabled = !canOrder || selectedIndex >= objects.length - 1;
            layerActionButtons.sendBackward.disabled = !canOrder || selectedIndex <= minimumIndex;
            layerActionButtons.sendToBack.disabled = !canOrder || selectedIndex <= minimumIndex;
            layerActionButtons.toggleLock.disabled = !hasSingleObject || selected.isBackground;

            const lockIcon = layerActionButtons.toggleLock.querySelector("i");
            const nextAction = isObjectLocked(selected) ? "Desbloquear" : "Bloquear";
            layerActionButtons.toggleLock.title = `${nextAction} elemento`;
            layerActionButtons.toggleLock.setAttribute("aria-label", `${nextAction} elemento`);
            lockIcon.className = `fa-solid ${isObjectLocked(selected) ? "fa-lock-open" : "fa-lock"}`;
        };

        const renderLayers = () => {
            const objects = canvas.getObjects();
            layersList.replaceChildren();
            layersCount.textContent = String(objects.length);
            layersEmpty.hidden = objects.length > 0;

            [...objects].reverse().forEach((object) => {
                const item = document.createElement("div");
                const selected = isLayerSelected(object);
                const locked = isObjectLocked(object);
                const hidden = isObjectHidden(object);

                item.className = [
                    "template-layer-item",
                    selected ? "is-selected" : "",
                    locked ? "is-locked" : "",
                    hidden ? "is-hidden" : ""
                ].filter(Boolean).join(" ");
                item.setAttribute("role", "listitem");

                const selectButton = document.createElement("button");
                selectButton.type = "button";
                selectButton.className = "template-layer-select";
                selectButton.setAttribute("aria-pressed", String(selected));
                selectButton.setAttribute("aria-label", `Seleccionar ${getLayerName(object)}`);
                selectButton.addEventListener("click", () => selectLayerObject(object));

                const icon = document.createElement("span");
                icon.className = "template-layer-icon";
                icon.innerHTML = `<i class="fa-solid ${getLayerIcon(object)}"></i>`;

                const name = document.createElement("span");
                name.className = "template-layer-name";
                name.textContent = getLayerName(object);

                const indicators = document.createElement("span");
                indicators.className = "template-layer-indicators";

                if (locked) {
                    const lock = document.createElement("i");
                    lock.className = "fa-solid fa-lock";
                    lock.title = "Bloqueado";
                    lock.setAttribute("aria-label", "Bloqueado");
                    indicators.append(lock);
                }

                selectButton.append(icon, name, indicators);

                const visibilityButton = document.createElement("button");
                visibilityButton.type = "button";
                visibilityButton.className = "template-layer-visibility";
                visibilityButton.title = hidden ? "Mostrar capa" : "Ocultar capa";
                visibilityButton.setAttribute("aria-label", visibilityButton.title);
                visibilityButton.innerHTML = `<i class="fa-solid ${hidden ? "fa-eye-slash" : "fa-eye"}"></i>`;
                visibilityButton.addEventListener("click", () => toggleObjectVisibility(object));

                item.append(selectButton, visibilityButton);
                layersList.append(item);
            });
        };

        const updateProperties = () => {
            const selected = getSelectedObject();
            const selectedIsText = isTextObject(selected);
            const hasSingleObject = Boolean(selected && !isActiveSelection(selected));
            const isBackground = Boolean(selected?.isBackground);
            const isLocked = isObjectLocked(selected);
            const canEditProperties = hasSingleObject && !isBackground && !isLocked;

            duplicateButton.disabled = !hasSingleObject || isBackground;
            deleteButton.disabled = !selected || isBackground;
            propertiesEmpty.hidden = hasSingleObject && !isBackground;
            textProperties.hidden = !selectedIsText || !hasSingleObject;
            updateLayerActionButtons();

            if (!hasSingleObject) {
                selectedElementLabel.textContent = selected ? "Hay varios elementos seleccionados." : "Selecciona un elemento del lienzo.";
                setFieldsDisabled(true);
                return;
            }

            if (isBackground) {
                selectedElementLabel.textContent = "Fondo bloqueado";
                setFieldsDisabled(true);
                return;
            }

            const layerName = getLayerName(selected);
            selectedElementLabel.textContent = isLocked
                ? `${layerName} bloqueado`
                : `${layerName} seleccionado`;

            setFieldsDisabled(!canEditProperties);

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

        const refreshEditorUi = () => {
            updateProperties();
            renderLayers();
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
            refreshEditorUi();
            scheduleHistory();
        };

        const getObjectFootprint = (object) => {
            const width = object.getScaledWidth?.() || object.width || 1;
            const height = object.getScaledHeight?.() || object.height || 1;
            const radians = (Number(object.angle) || 0) * (Math.PI / 180);
            const cosine = Math.abs(Math.cos(radians));
            const sine = Math.abs(Math.sin(radians));

            return {
                width: (width * cosine) + (height * sine),
                height: (width * sine) + (height * cosine)
            };
        };

        const getSafePositionBounds = (object, margin = 24) => {
            const footprint = getObjectFootprint(object);
            const safeWidth = Math.min(footprint.width, state.pageWidth - (margin * 2));
            const safeHeight = Math.min(footprint.height, state.pageHeight - (margin * 2));

            return {
                minimumLeft: margin + (safeWidth / 2),
                maximumLeft: state.pageWidth - margin - (safeWidth / 2),
                minimumTop: margin + (safeHeight / 2),
                maximumTop: state.pageHeight - margin - (safeHeight / 2)
            };
        };

        const fitObjectInsidePage = (object, margin = 24) => {
            const maximumWidth = Math.max(1, state.pageWidth - (margin * 2));
            const maximumHeight = Math.max(1, state.pageHeight - (margin * 2));
            const footprint = getObjectFootprint(object);
            const scaleFactor = Math.min(1, maximumWidth / footprint.width, maximumHeight / footprint.height);

            if (scaleFactor < 1 && object.scaleX && object.scaleY) {
                object.set({
                    scaleX: object.scaleX * scaleFactor,
                    scaleY: object.scaleY * scaleFactor
                });
            }
        };

        const getLastElementPosition = () => {
            if (state.lastPlacement) {
                return state.lastPlacement;
            }

            const lastObject = [...canvas.getObjects()].reverse().find((object) => !object.isBackground);

            if (!lastObject) {
                return null;
            }

            return {
                left: Number(lastObject.left) || 0,
                top: Number(lastObject.top) || 0
            };
        };

        const getNextElementPosition = (object, verticalRatio = 0.32) => {
            const bounds = getSafePositionBounds(object);
            const offset = 28;
            const lastPosition = getLastElementPosition();
            let left = clamp(state.pageWidth / 2, bounds.minimumLeft, bounds.maximumLeft);
            let top = clamp(state.pageHeight * verticalRatio, bounds.minimumTop, bounds.maximumTop);

            if (lastPosition) {
                left = lastPosition.left + (offset * state.placementDirectionX);
                top = lastPosition.top + (offset * state.placementDirectionY);

                if (left < bounds.minimumLeft || left > bounds.maximumLeft) {
                    state.placementDirectionX *= -1;
                    left = lastPosition.left + (offset * state.placementDirectionX);
                }

                if (top < bounds.minimumTop || top > bounds.maximumTop) {
                    state.placementDirectionY *= -1;
                    top = lastPosition.top + (offset * state.placementDirectionY);
                }

                left = clamp(left, bounds.minimumLeft, bounds.maximumLeft);
                top = clamp(top, bounds.minimumTop, bounds.maximumTop);
            }

            state.nextPlacementIndex += 1;
            state.lastPlacement = { left, top };

            return { left, top };
        };

        const commitCanvasChange = () => {
            canvas.requestRenderAll();
            refreshEditorUi();
            recordHistory();
        };

        const selectLayerObject = (object) => {
            if (!object || !canvas.getObjects().includes(object)) {
                return;
            }

            const wasHidden = isObjectHidden(object);

            if (wasHidden) {
                flushPendingHistory();
                setObjectVisibility(object, true);
            }

            canvas.setActiveObject(object);
            canvas.requestRenderAll();

            if (wasHidden) {
                commitCanvasChange();
                showStatus(`${getLayerName(object)} se mostró y quedó seleccionado.`, "success");
                return;
            }

            refreshEditorUi();
        };

        const toggleObjectVisibility = (object) => {
            if (!object || !canvas.getObjects().includes(object)) {
                return;
            }

            const shouldShow = isObjectHidden(object);
            flushPendingHistory();
            setObjectVisibility(object, shouldShow);

            const activeObject = getSelectedObject();
            const objectWasSelected = activeObject === object || Boolean(
                isActiveSelection(activeObject) && activeObject.getObjects?.().includes(object)
            );

            if (!shouldShow && objectWasSelected) {
                canvas.discardActiveObject();
            }

            commitCanvasChange();
            showStatus(shouldShow ? `${getLayerName(object)} se mostró.` : `${getLayerName(object)} se ocultó.`, "success");
        };

        const toggleSelectedObjectLock = () => {
            const selected = getSelectedObject();

            if (!selected || isActiveSelection(selected) || selected.isBackground) {
                return;
            }

            const shouldLock = !isObjectLocked(selected);
            flushPendingHistory();
            setObjectLocked(selected, shouldLock);
            commitCanvasChange();
            showStatus(shouldLock ? "Elemento bloqueado." : "Elemento desbloqueado.", "success");
        };

        const changeLayerOrder = (direction) => {
            const selected = getSelectedObject();

            if (!selected || isActiveSelection(selected) || selected.isBackground) {
                return;
            }

            const objects = canvas.getObjects();
            const currentIndex = objects.indexOf(selected);
            const minimumIndex = state.backgroundObject && objects.includes(state.backgroundObject) ? 1 : 0;
            let nextIndex = currentIndex;
            let message = "";

            if (direction === "front") {
                nextIndex = objects.length - 1;
                message = "Elemento traído al frente.";
            }

            if (direction === "forward") {
                nextIndex = Math.min(objects.length - 1, currentIndex + 1);
                message = "Elemento subió una capa.";
            }

            if (direction === "backward") {
                nextIndex = Math.max(minimumIndex, currentIndex - 1);
                message = "Elemento bajó una capa.";
            }

            if (direction === "back") {
                nextIndex = minimumIndex;
                message = "Elemento enviado al fondo.";
            }

            flushPendingHistory();

            if (moveObjectTo(selected, nextIndex)) {
                commitCanvasChange();
                showStatus(message, "success");
            }
        };

        const addText = (content, kind = "text") => {
            const text = assignObjectMetadata(new fabric.IText(content, {
                left: state.pageWidth / 2,
                top: state.pageHeight * 0.32,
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
            fitObjectInsidePage(text);
            const position = getNextElementPosition(text);
            text.set(position);

            flushPendingHistory();
            canvas.add(text);
            canvas.setActiveObject(text);
            commitCanvasChange();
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
                image.set({
                    left: state.pageWidth / 2,
                    top: state.pageHeight * 0.48,
                    originX: "center",
                    originY: "center",
                    scaleX: scale,
                    scaleY: scale,
                    cornerColor: "#2563eb",
                    cornerStrokeColor: "#1d4ed8",
                    transparentCorners: false
                });
                fitObjectInsidePage(image);
                const position = getNextElementPosition(image, 0.48);
                image.set(position);

                flushPendingHistory();
                canvas.add(image);
                canvas.setActiveObject(image);
                commitCanvasChange();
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

                flushPendingHistory();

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
                commitCanvasChange();
                showStatus("Fondo actualizado. Puedes seguir agregando elementos encima.", "success");
            } catch (error) {
                showStatus(error.message || "No fue posible aplicar el fondo.", "error");
            }
        };

        const deleteSelection = () => {
            const selected = getSelectedObject();

            if (!selected || selected.isBackground) {
                return;
            }

            flushPendingHistory();

            if (isActiveSelection(selected)) {
                [...selected.getObjects()].forEach((object) => canvas.remove(object));
            } else {
                canvas.remove(selected);
            }

            canvas.discardActiveObject();
            commitCanvasChange();
            showStatus("Elemento eliminado del lienzo.", "success");
        };

        const duplicateSelection = async () => {
            const selected = getSelectedObject();

            if (!selected || isActiveSelection(selected) || selected.isBackground) {
                return;
            }

            try {
                const duplicate = await selected.clone();
                assignObjectMetadata(duplicate, selected.data?.kind || "element");
                setObjectData(duplicate, { hidden: false });
                setObjectLocked(duplicate, false);
                fitObjectInsidePage(duplicate);
                const position = getNextElementPosition(duplicate, 0.4);
                duplicate.set({
                    ...position,
                    visible: true
                });

                flushPendingHistory();
                canvas.add(duplicate);
                canvas.setActiveObject(duplicate);
                commitCanvasChange();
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

                const objectMetadata = Array.isArray(snapshot.objectMetadata) ? snapshot.objectMetadata : [];

                canvas.getObjects().forEach((object, index) => {
                    const metadata = objectMetadata[index];
                    const kind = metadata?.kind || inferObjectKind(object);
                    const locked = metadata ? Boolean(metadata.locked) : Boolean(object.data?.locked);
                    const hidden = metadata ? Boolean(metadata.hidden) : Boolean(object.data?.hidden);

                    if (metadata) {
                        object.set({
                            id: metadata.id || object.id,
                            isBackground: Boolean(metadata.isBackground)
                        });
                    }

                    setObjectData(object, { kind, locked, hidden });

                    if (!object.id) {
                        assignObjectMetadata(object, kind);
                    }

                    if (!object.isBackground) {
                        setObjectLocked(object, isObjectLocked(object));
                    }
                });

                state.backgroundObject = canvas.getObjects().find((object) => object.isBackground) || null;

                if (state.backgroundObject) {
                    lockBackground(state.backgroundObject);
                    resizeBackground();
                    sendObjectToBack(state.backgroundObject);
                }

                state.nextPlacementIndex = canvas.getObjects().filter((object) => !object.isBackground).length;
                state.placementDirectionX = 1;
                state.placementDirectionY = 1;
                state.lastPlacement = null;
                state.lastPlacement = getLastElementPosition();

                canvas.discardActiveObject();
                canvas.requestRenderAll();
            } finally {
                state.isRestoring = false;
                refreshEditorUi();
            }
        };

        const moveHistory = async (direction) => {
            if (state.isNavigatingHistory) {
                return;
            }

            flushPendingHistory();
            const nextIndex = state.historyIndex + direction;

            if (nextIndex < 0 || nextIndex >= state.history.length) {
                return;
            }

            const previousIndex = state.historyIndex;
            window.clearTimeout(state.historyTimer);
            state.isNavigatingHistory = true;
            state.historyIndex = nextIndex;
            updateHistoryControls();

            try {
                await restoreSnapshot(state.history[state.historyIndex]);
                showStatus(direction < 0 ? "Cambio deshecho." : "Cambio rehecho.", "success");
            } catch (error) {
                state.historyIndex = previousIndex;
                showStatus("No fue posible restaurar ese cambio del historial.", "error");
            } finally {
                state.isNavigatingHistory = false;
                updateHistoryControls();
            }
        };

        const saveTemplate = () => {
            try {
                const payload = {
                    schemaVersion: 3,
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

                if (!selected || selected.isBackground || isObjectLocked(selected) || isActiveSelection(selected) || Number.isNaN(value)) {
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

            if (!isTextObject(selected) || isObjectLocked(selected)) {
                return;
            }

            selected.set("text", propertyFields.text.value);
            renderSelectedObject();
        });

        propertyFields.color.addEventListener("input", () => {
            const selected = getSelectedObject();

            if (!isTextObject(selected) || isObjectLocked(selected)) {
                return;
            }

            selected.set("fill", propertyFields.color.value);
            renderSelectedObject();
        });

        canvas.on({
            "selection:created": refreshEditorUi,
            "selection:updated": refreshEditorUi,
            "selection:cleared": refreshEditorUi,
            "object:added": () => {
                refreshEditorUi();
                scheduleHistory();
            },
            "object:modified": () => {
                refreshEditorUi();
                scheduleHistory();
            },
            "object:removed": () => {
                refreshEditorUi();
                scheduleHistory();
            },
            "text:changed": () => {
                refreshEditorUi();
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
        layerActionButtons.bringToFront.addEventListener("click", () => changeLayerOrder("front"));
        layerActionButtons.bringForward.addEventListener("click", () => changeLayerOrder("forward"));
        layerActionButtons.sendBackward.addEventListener("click", () => changeLayerOrder("backward"));
        layerActionButtons.sendToBack.addEventListener("click", () => changeLayerOrder("back"));
        layerActionButtons.toggleLock.addEventListener("click", toggleSelectedObjectLock);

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
        refreshEditorUi();
        window.requestAnimationFrame(fitCanvas);
        restoreSavedTemplate();
    };

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", initializeEditor);
    } else {
        initializeEditor();
    }
})();
