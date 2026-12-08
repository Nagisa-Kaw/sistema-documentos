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
        fabric.FabricObject.customProperties = [...new Set([
            ...(fabric.FabricObject.customProperties || []), "id", "data", "isBackground"
        ])];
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
        const canvasOverlay = document.getElementById("templateCanvasOverlay");
        const toggleGridButton = document.getElementById("toggleGrid");
        const toggleSnappingButton = document.getElementById("toggleSnapping");
        const selectionToolbar = document.getElementById("selectionToolbar");
        const selectionToolbarLabel = document.getElementById("selectionToolbarLabel");
        const selectionActionButtons = {
            alignLeft: document.getElementById("alignLeft"),
            alignCenterHorizontal: document.getElementById("alignCenterHorizontal"),
            alignRight: document.getElementById("alignRight"),
            alignTop: document.getElementById("alignTop"),
            alignCenterVertical: document.getElementById("alignCenterVertical"),
            alignBottom: document.getElementById("alignBottom"),
            distributeHorizontal: document.getElementById("distributeHorizontal"),
            distributeVertical: document.getElementById("distributeVertical"),
            groupSelection: document.getElementById("groupSelection"),
            ungroupSelection: document.getElementById("ungroupSelection")
        };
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
            color: document.getElementById("propertyColor"),
            fontFamily: document.getElementById("propertyFontFamily"),
            textAlign: document.getElementById("propertyTextAlign"),
            bold: document.getElementById("propertyBold"),
            italic: document.getElementById("propertyItalic"),
            underline: document.getElementById("propertyUnderline"),
            opacity: document.getElementById("propertyOpacity"),
            lineHeight: document.getElementById("propertyLineHeight"),
            charSpacing: document.getElementById("propertyCharSpacing"),
            textTransform: document.getElementById("propertyTextTransform"),
            autoFit: document.getElementById("propertyAutoFit"),
            autoCenter: document.getElementById("propertyAutoCenter"),
            minFontSize: document.getElementById("propertyMinFontSize")
        };
        const layout = window.DocumentoLayout;
        layout.install(fabric);
        const paperFormats = layout.formats;
        const pageWidthInput = document.getElementById("paperWidthMm");
        const pageHeightInput = document.getElementById("paperHeightMm");
        const gridSpacingInput = document.getElementById("gridSpacing");
        const snapGridInput = document.getElementById("snapToGrid");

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
            lastPlacement: null,
            showGrid: false,
            snappingEnabled: true,
            gridSize: 24,
            snapToGrid: false,
            activeGuides: []
        };

        const canvas = new fabric.Canvas(canvasElement, {
            backgroundColor: "#ffffff",
            preserveObjectStacking: true,
            selection: true,
            selectionKey: "shiftKey",
            stopContextMenu: true
        });

        const clamp = (value, minimum, maximum) => Math.min(Math.max(value, minimum), maximum);
        const roundValue = (value) => Math.round((Number(value) || 0) * 100) / 100;
        const numericEdits = new WeakMap();
        // Un refresco del lienzo no debe reemplazar el borrador que se está tecleando.
        const setNumericFieldValue = (field, value) => {
            const edit = numericEdits.get(field);
            if (edit && !edit.committing && document.activeElement === field
                && (!edit.selectionScoped || edit.object === getSelectedObject())) return;
            field.value = value;
        };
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
        const isGroupObject = (object) => Boolean(
            object && !isActiveSelection(object) && (
                object?.data?.kind === "group" || hasType(object, ["Group", "group"])
            )
        );
        const isTypingTarget = (target) => ["INPUT", "TEXTAREA", "SELECT"].includes(target?.tagName);

        const getSelectedObject = () => {
            return canvas.getActiveObject() || null;
        };

        const getSelectionObjects = (selected = getSelectedObject()) => {
            if (!selected) {
                return [];
            }

            return isActiveSelection(selected) ? [...(selected.getObjects?.() || [])] : [selected];
        };

        const getEditableSelectionObjects = (selected = getSelectedObject()) => {
            return getSelectionObjects(selected).filter((object) => object && !object.isBackground);
        };

        const clearTemporaryGuides = () => {
            if (state.activeGuides.length) {
                state.activeGuides = [];
                updateCanvasOverlay();
            }
        };

        const updatePaperSummary = () => {
            const paper = paperFormats[state.format];
            const orientationLabel = state.orientation === "portrait" ? "Vertical" : "Horizontal";
            paperSummary.textContent = `${paper?.label || "Personalizado"} · ${orientationLabel} · ${layout.ptToMm(state.pageWidth).toFixed(1)} × ${layout.ptToMm(state.pageHeight).toFixed(1)} mm`;
            setNumericFieldValue(pageWidthInput, layout.ptToMm(state.pageWidth).toFixed(3));
            setNumericFieldValue(pageHeightInput, layout.ptToMm(state.pageHeight).toFixed(3));
        };

        const updateOverflowWarning = () => {
            const outside = canvas.getObjects().filter(o => !o.isBackground && !isObjectHidden(o)).filter(o => {
                const b = o.getBoundingRect();
                return b.left < -.1 || b.top < -.1 || b.left + b.width > state.pageWidth + .1 || b.top + b.height > state.pageHeight + .1;
            });
            const warning = document.getElementById("pageOverflowWarning");
            let overflowingText = 0;
            const inspect = objects => objects.forEach(o => {
                if (isObjectHidden(o)) return;
                if (o.__textOverflow) overflowingText++;
                if (o.getObjects) inspect(o.getObjects());
            });
            inspect(canvas.getObjects());
            warning.hidden = !outside.length && !overflowingText;
            warning.textContent = [
                outside.length ? `${outside.length} elemento(s) fuera de la hoja. No se movieron ni escalaron: ajusta la página o sus posiciones.` : "",
                overflowingText ? `${overflowingText} texto(s) exceden su área al tamaño mínimo. Amplía la caja o revisa el contenido; no se ocultó.` : ""
            ].filter(Boolean).join(" ");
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

        const addOverlayGuide = (orientation, position, isCenter = false) => {
            if (!canvasOverlay || !Number.isFinite(position)) {
                return;
            }

            const guide = document.createElement("span");
            guide.className = [
                "template-alignment-guide",
                `is-${orientation}`,
                isCenter ? "is-center" : ""
            ].filter(Boolean).join(" ");

            if (orientation === "vertical") {
                guide.style.left = `${clamp(position / state.pageWidth, 0, 1) * 100}%`;
            } else {
                guide.style.top = `${clamp(position / state.pageHeight, 0, 1) * 100}%`;
            }

            canvasOverlay.append(guide);
        };

        const updateCanvasOverlay = () => {
            if (!canvasOverlay) {
                return;
            }

            canvasOverlay.replaceChildren();
            canvasOverlay.classList.toggle("is-grid-visible", state.showGrid);
            canvasOverlay.style.setProperty("--template-grid-size", `${state.gridSize * state.zoom}px`);
            setNumericFieldValue(gridSpacingInput, state.gridSize);
            snapGridInput.checked = state.snapToGrid;
            addOverlayGuide("vertical", state.pageWidth / 2, true);
            addOverlayGuide("horizontal", state.pageHeight / 2, true);

            const renderedGuides = new Set();
            state.activeGuides.forEach((guide) => {
                const key = `${guide.orientation}-${Math.round(guide.position * 100) / 100}`;

                if (!renderedGuides.has(key)) {
                    renderedGuides.add(key);
                    addOverlayGuide(guide.orientation, guide.position);
                }
            });

            toggleGridButton?.classList.toggle("is-active", state.showGrid);
            toggleGridButton?.setAttribute("aria-pressed", String(state.showGrid));
            toggleGridButton?.setAttribute("title", state.showGrid ? "Ocultar cuadrícula" : "Mostrar cuadrícula");
            toggleGridButton?.setAttribute("aria-label", state.showGrid ? "Ocultar cuadrícula" : "Mostrar cuadrícula");
            toggleSnappingButton?.classList.toggle("is-active", state.snappingEnabled);
            toggleSnappingButton?.setAttribute("aria-pressed", String(state.snappingEnabled));
            toggleSnappingButton?.setAttribute("title", state.snappingEnabled ? "Desactivar alineación automática" : "Activar alineación automática");
            toggleSnappingButton?.setAttribute("aria-label", state.snappingEnabled ? "Desactivar alineación automática" : "Activar alineación automática");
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
            updateCanvasOverlay();
        };

        const applyPageSize = () => {
            const paper = paperFormats[state.format];
            const isPortrait = state.orientation === "portrait";
            if (paper) {
                state.pageWidth = isPortrait ? paper.width : paper.height;
                state.pageHeight = isPortrait ? paper.height : paper.width;
            }
            updatePaperSummary();
            applyCanvasViewport();
            updateOverflowWarning();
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
            schemaVersion: 4,
            format: state.format,
            orientation: state.orientation,
            pageWidth: state.pageWidth,
            pageHeight: state.pageHeight,
            showGrid: state.showGrid,
            snappingEnabled: state.snappingEnabled,
            gridSize: state.gridSize,
            snapToGrid: state.snapToGrid,
            canvas: canvas.toObject(["id", "data", "isBackground"]),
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

            if (isGroupObject(object)) {
                return "group";
            }

            if (isTextObject(object)) {
                return /^\{\{[^}]+\}\}$/.test(object.text?.trim() || "") ? "variable" : "text";
            }

            return hasType(object, ["Image", "image"]) ? "image" : "element";
        };

        const getLayerName = (object) => {
            if (object?.data?.name) return object.data.name;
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

            if (kind === "group") {
                const count = object.getObjects?.().length || 0;
                return `Grupo${count ? ` (${count})` : ""}`;
            }

            return isTextObject(object) ? "Texto" : "Elemento";
        };

        const getLayerIcon = (object) => {
            if (object?.isBackground) {
                return "fa-panorama";
            }

            const kind = inferObjectKind(object);

            if (kind === "firmante") return "fa-file-signature";

            if (kind === "image") {
                return "fa-image";
            }

            if (kind === "group") {
                return "fa-object-group";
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
            const editableSelection = getEditableSelectionObjects(selected);
            const canToggleLock = editableSelection.length > 0;
            const objects = canvas.getObjects();
            const selectedIndex = objects.indexOf(selected);
            const minimumIndex = state.backgroundObject && objects.includes(state.backgroundObject) ? 1 : 0;

            layerActionButtons.bringToFront.disabled = !canOrder || selectedIndex >= objects.length - 1;
            layerActionButtons.bringForward.disabled = !canOrder || selectedIndex >= objects.length - 1;
            layerActionButtons.sendBackward.disabled = !canOrder || selectedIndex <= minimumIndex;
            layerActionButtons.sendToBack.disabled = !canOrder || selectedIndex <= minimumIndex;
            layerActionButtons.toggleLock.disabled = !canToggleLock;

            const lockIcon = layerActionButtons.toggleLock.querySelector("i");
            const isEveryObjectLocked = canToggleLock && editableSelection.every((object) => isObjectLocked(object));
            const nextAction = isEveryObjectLocked ? "Desbloquear" : "Bloquear";
            const labelSuffix = editableSelection.length > 1 ? " elementos" : " elemento";
            layerActionButtons.toggleLock.title = `${nextAction}${labelSuffix}`;
            layerActionButtons.toggleLock.setAttribute("aria-label", `${nextAction}${labelSuffix}`);
            lockIcon.className = `fa-solid ${isEveryObjectLocked ? "fa-lock-open" : "fa-lock"}`;
        };

        const updateSelectionToolbar = () => {
            const selected = getSelectedObject();
            const selectionObjects = getEditableSelectionObjects(selected);
            const isMultiSelection = isActiveSelection(selected) && selectionObjects.length > 1;
            const isSingleGroup = isGroupObject(selected);
            const shouldShow = isMultiSelection || isSingleGroup;
            const containsLockedObject = selectionObjects.some((object) => isObjectLocked(object));
            const canTransform = isMultiSelection && !containsLockedObject;

            selectionToolbar.hidden = !shouldShow;

            if (!shouldShow) {
                return;
            }

            selectionToolbarLabel.textContent = isSingleGroup
                ? "Grupo seleccionado"
                : `${selectionObjects.length} elementos seleccionados`;

            [
                selectionActionButtons.alignLeft,
                selectionActionButtons.alignCenterHorizontal,
                selectionActionButtons.alignRight,
                selectionActionButtons.alignTop,
                selectionActionButtons.alignCenterVertical,
                selectionActionButtons.alignBottom
            ].forEach((button) => {
                button.disabled = !canTransform;
            });

            selectionActionButtons.distributeHorizontal.disabled = !canTransform || selectionObjects.length < 3;
            selectionActionButtons.distributeVertical.disabled = !canTransform || selectionObjects.length < 3;
            selectionActionButtons.groupSelection.disabled = !canTransform;
            selectionActionButtons.ungroupSelection.disabled = !isSingleGroup || isObjectLocked(selected) || selected?.data?.kind === "firmante";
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
                    hidden ? "is-hidden" : "",
                    isGroupObject(object) ? "is-group" : ""
                ].filter(Boolean).join(" ");
                item.setAttribute("role", "listitem");

                const selectButton = document.createElement("button");
                selectButton.type = "button";
                selectButton.className = "template-layer-select";
                selectButton.setAttribute("aria-pressed", String(selected));
                selectButton.setAttribute("aria-label", `Seleccionar ${getLayerName(object)}`);
                selectButton.addEventListener("click", (event) => selectLayerObject(object, event.shiftKey));

                const icon = document.createElement("span");
                icon.className = "template-layer-icon";
                icon.innerHTML = `<i class="fa-solid ${getLayerIcon(object)}"></i>`;

                const name = document.createElement("span");
                name.className = "template-layer-name";
                name.textContent = getLayerName(object);

                if (isGroupObject(object)) {
                    const groupCount = document.createElement("small");
                    groupCount.className = "template-layer-group-count";
                    groupCount.textContent = `${object.getObjects?.().length || 0} elementos`;
                    name.append(groupCount);
                }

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

            duplicateButton.disabled = !selected || isBackground;
            const isMultiSelection = isActiveSelection(selected) && getEditableSelectionObjects(selected).length > 1;
            duplicateButton.title = isMultiSelection ? "Duplicar selección" : "Duplicar elemento seleccionado";
            duplicateButton.setAttribute("aria-label", duplicateButton.title);
            deleteButton.disabled = !selected || getEditableSelectionObjects(selected).length === 0;
            propertiesEmpty.hidden = hasSingleObject && !isBackground;
            textProperties.hidden = !selectedIsText || !hasSingleObject;
            updateLayerActionButtons();
            updateSelectionToolbar();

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
            setNumericFieldValue(propertyFields.x, roundValue(selected.left));
            setNumericFieldValue(propertyFields.y, roundValue(selected.top));
            setNumericFieldValue(propertyFields.width, roundValue(selected.getScaledWidth()));
            setNumericFieldValue(propertyFields.height, roundValue(selected.getScaledHeight()));
            setNumericFieldValue(propertyFields.rotation, roundValue(selected.angle));

            if (selectedIsText) {
                const p = selected.data?.textLayout;
                propertyFields.text.value = p?.sourceText ?? selected.text ?? "";
                setNumericFieldValue(propertyFields.fontSize, p?.baseFontSize ?? roundValue(selected.fontSize || 16));
                propertyFields.color.value = normalizeColor(selected.fill, "#1f2937");
                propertyFields.fontFamily.value = p?.fontFamily ?? selected.fontFamily;
                propertyFields.textAlign.value = p?.textAlign ?? selected.textAlign;
                propertyFields.bold.checked = ["bold", "700", 700].includes(selected.fontWeight);
                propertyFields.italic.checked = selected.fontStyle === "italic";
                propertyFields.underline.checked = Boolean(selected.underline);
                setNumericFieldValue(propertyFields.opacity, selected.opacity);
                setNumericFieldValue(propertyFields.lineHeight, selected.lineHeight);
                setNumericFieldValue(propertyFields.charSpacing, selected.charSpacing);
                propertyFields.textTransform.value = p?.textTransform ?? "normal";
                propertyFields.autoFit.checked = Boolean(p?.autoFit);
                propertyFields.autoCenter.checked = Boolean(p?.autoCenter);
                propertyFields.minFontSize.max = String(p?.baseFontSize ?? selected.fontSize);
                setNumericFieldValue(propertyFields.minFontSize, p?.minFontSize ?? Math.min(10, selected.fontSize));
            }
        };

        const refreshEditorUi = () => {
            updateProperties();
            renderLayers();
            updateOverflowWarning();
            root.dispatchEvent(new CustomEvent("editor:selection"));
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

        const renderSelectedObject = (constrain = true) => {
            const selected = getSelectedObject();

            selected?.setCoords();
            if (constrain && selected && !isActiveSelection(selected)) {
                fitObjectInsidePage(selected, 0);
                selected.setCoords();
                keepObjectsInsidePage([selected]);
            }

            selected?.setCoords();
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

        const getObjectBounds = (object) => {
            const absoluteBounds = object?.getBoundingRect?.();

            if (absoluteBounds && [absoluteBounds.left, absoluteBounds.top, absoluteBounds.width, absoluteBounds.height]
                .every((value) => Number.isFinite(value))) {
                const left = absoluteBounds.left;
                const top = absoluteBounds.top;
                const width = absoluteBounds.width;
                const height = absoluteBounds.height;

                return {
                    left,
                    right: left + width,
                    top,
                    bottom: top + height,
                    centerX: left + (width / 2),
                    centerY: top + (height / 2),
                    width,
                    height
                };
            }

            const footprint = getObjectFootprint(object);
            const centerX = Number(object?.left) || 0;
            const centerY = Number(object?.top) || 0;

            return {
                left: centerX - (footprint.width / 2),
                right: centerX + (footprint.width / 2),
                top: centerY - (footprint.height / 2),
                bottom: centerY + (footprint.height / 2),
                centerX,
                centerY,
                width: footprint.width,
                height: footprint.height
            };
        };

        const getObjectsBounds = (objects) => {
            const validObjects = objects.filter(Boolean);

            if (!validObjects.length) {
                return null;
            }

            const boundaries = validObjects.map(getObjectBounds);
            const left = Math.min(...boundaries.map((bounds) => bounds.left));
            const right = Math.max(...boundaries.map((bounds) => bounds.right));
            const top = Math.min(...boundaries.map((bounds) => bounds.top));
            const bottom = Math.max(...boundaries.map((bounds) => bounds.bottom));

            return {
                left,
                right,
                top,
                bottom,
                centerX: (left + right) / 2,
                centerY: (top + bottom) / 2,
                width: right - left,
                height: bottom - top
            };
        };

        const offsetObjects = (objects, offsetX = 0, offsetY = 0) => {
            objects.forEach((object) => {
                const delta = object.group
                    ? new fabric.Point(offsetX, offsetY).transform(fabric.util.invertTransform(object.group.calcTransformMatrix()), true)
                    : { x: offsetX, y: offsetY };
                object.set({
                    left: (Number(object.left) || 0) + delta.x,
                    top: (Number(object.top) || 0) + delta.y
                });
                object.setCoords();
            });
        };

        const keepObjectsInsidePage = (objects) => {
            const bounds = getObjectsBounds(objects);

            if (!bounds) {
                return;
            }

            let offsetX = 0;
            let offsetY = 0;

            if (bounds.width >= state.pageWidth) {
                offsetX = (state.pageWidth / 2) - bounds.centerX;
            } else if (bounds.left < 0) {
                offsetX = -bounds.left;
            } else if (bounds.right > state.pageWidth) {
                offsetX = state.pageWidth - bounds.right;
            }

            if (bounds.height >= state.pageHeight) {
                offsetY = (state.pageHeight / 2) - bounds.centerY;
            } else if (bounds.top < 0) {
                offsetY = -bounds.top;
            } else if (bounds.bottom > state.pageHeight) {
                offsetY = state.pageHeight - bounds.bottom;
            }

            if (offsetX || offsetY) {
                offsetObjects(objects, offsetX, offsetY);
            }
        };

        const getSnapReferencePoints = (bounds, axis) => {
            if (axis === "x") {
                return [
                    { value: bounds.left, guide: "vertical" },
                    { value: bounds.centerX, guide: "vertical" },
                    { value: bounds.right, guide: "vertical" }
                ];
            }

            return [
                { value: bounds.top, guide: "horizontal" },
                { value: bounds.centerY, guide: "horizontal" },
                { value: bounds.bottom, guide: "horizontal" }
            ];
        };

        const findSnapOffset = (bounds, selectedObjects, axis) => {
            const isHorizontalAxis = axis === "x";
            const pageLimit = isHorizontalAxis ? state.pageWidth : state.pageHeight;
            const center = pageLimit / 2;
            const orientation = isHorizontalAxis ? "vertical" : "horizontal";
            const tolerance = 8 / state.zoom;
            const candidates = [0, center, pageLimit];
            const selectedSet = new Set(selectedObjects);

            canvas.getObjects().forEach((object) => {
                if (selectedSet.has(object) || object.isBackground || isObjectHidden(object)) {
                    return;
                }

                const objectBounds = getObjectBounds(object);
                const references = isHorizontalAxis
                    ? [objectBounds.left, objectBounds.centerX, objectBounds.right]
                    : [objectBounds.top, objectBounds.centerY, objectBounds.bottom];
                candidates.push(...references);
            });

            let closestMatch = null;
            getSnapReferencePoints(bounds, axis).forEach((reference) => {
                candidates.forEach((candidate) => {
                    const offset = candidate - reference.value;

                    if (Math.abs(offset) <= tolerance && (!closestMatch || Math.abs(offset) < Math.abs(closestMatch.offset))) {
                        closestMatch = { offset, orientation, position: candidate };
                    }
                });
            });

            return closestMatch;
        };

        const snapMovingSelection = (target) => {
            const selectedObjects = getEditableSelectionObjects(target);

            if (!state.snappingEnabled || !selectedObjects.length || selectedObjects.some((object) => isObjectLocked(object))) {
                clearTemporaryGuides();
                return;
            }

            const bounds = getObjectsBounds(selectedObjects);

            if (!bounds) {
                return;
            }

            // Hoja/centros/bordes de elementos tienen prioridad; grid completa los ejes sin guía.
            const gridMatch = (axis) => {
                if (!state.snapToGrid) return null;
                const position = axis === "x" ? bounds.left : bounds.top;
                const snapped = Math.round(position / state.gridSize) * state.gridSize;
                return Math.abs(snapped - position) <= 8 / state.zoom
                    ? { offset: snapped - position, orientation: axis === "x" ? "vertical" : "horizontal", position: snapped } : null;
            };
            const horizontalMatch = findSnapOffset(bounds, selectedObjects, "x") || gridMatch("x");
            const verticalMatch = findSnapOffset(bounds, selectedObjects, "y") || gridMatch("y");
            const offsetX = horizontalMatch?.offset || 0;
            const offsetY = verticalMatch?.offset || 0;

            if (offsetX || offsetY) {
                offsetObjects(selectedObjects, offsetX, offsetY);
            }

            keepObjectsInsidePage(selectedObjects);
            state.activeGuides = [horizontalMatch, verticalMatch]
                .filter(Boolean)
                .map(({ orientation, position }) => ({ orientation, position }));
            updateCanvasOverlay();
        };

        const constrainTransformedSelection = (target) => {
            const objects = getEditableSelectionObjects(target);

            if (!objects.length || objects.some((object) => isObjectLocked(object))) {
                return;
            }

            if (!isActiveSelection(target)) {
                fitObjectInsidePage(target, 0);
            }

            keepObjectsInsidePage(objects);
            target?.setCoords?.();
        };

        const applyActiveSelectionLockState = () => {
            const selected = getSelectedObject();

            if (!isActiveSelection(selected)) {
                return;
            }

            const containsLockedObject = getSelectionObjects(selected).some((object) => isObjectLocked(object));
            selected.set({
                lockMovementX: containsLockedObject,
                lockMovementY: containsLockedObject,
                lockScalingX: containsLockedObject,
                lockScalingY: containsLockedObject,
                lockRotation: containsLockedObject,
                hasControls: !containsLockedObject
            });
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

        const selectLayerObject = (object, extendSelection = false) => {
            if (!object || !canvas.getObjects().includes(object)) {
                return;
            }

            const wasHidden = isObjectHidden(object);

            if (wasHidden) {
                flushPendingHistory();
                setObjectVisibility(object, true);
            }

            if (extendSelection && !object.isBackground) {
                const objects = getSelectionObjects(getSelectedObject()).filter((item) => !item.isBackground);
                const next = objects.includes(object) ? objects.filter((item) => item !== object) : [...objects, object];
                canvas.discardActiveObject();
                if (next.length > 1) canvas.setActiveObject(new fabric.ActiveSelection(next, { canvas }));
                else if (next.length === 1) canvas.setActiveObject(next[0]);
                applyActiveSelectionLockState();
            } else {
                canvas.discardActiveObject();
                canvas.setActiveObject(object);
            }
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
            const objects = getEditableSelectionObjects(selected);

            if (!objects.length) {
                return;
            }

            const shouldLock = !objects.every((object) => isObjectLocked(object));
            flushPendingHistory();
            objects.forEach((object) => setObjectLocked(object, shouldLock));
            applyActiveSelectionLockState();
            commitCanvasChange();
            showStatus(shouldLock
                ? `${objects.length > 1 ? "Elementos bloqueados" : "Elemento bloqueado"}.`
                : `${objects.length > 1 ? "Elementos desbloqueados" : "Elemento desbloqueado"}.`, "success");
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

        const getTransformableSelection = (minimum = 2) => {
            const objects = getEditableSelectionObjects();

            if (objects.length < minimum) {
                showStatus(minimum > 2 ? "Selecciona al menos tres elementos para distribuirlos." : "Selecciona al menos dos elementos.", "error");
                return null;
            }

            if (objects.some((object) => isObjectLocked(object))) {
                showStatus("Desbloquea los elementos seleccionados antes de modificar su posición.", "error");
                return null;
            }

            return objects;
        };

        const alignSelection = (alignment) => {
            const objects = getTransformableSelection();

            if (!objects) {
                return;
            }

            const selectionBounds = getObjectsBounds(objects);
            flushPendingHistory();

            objects.forEach((object) => {
                const bounds = getObjectBounds(object);
                let offsetX = 0;
                let offsetY = 0;

                if (alignment === "left") {
                    offsetX = selectionBounds.left - bounds.left;
                }

                if (alignment === "center-horizontal") {
                    offsetX = selectionBounds.centerX - bounds.centerX;
                }

                if (alignment === "right") {
                    offsetX = selectionBounds.right - bounds.right;
                }

                if (alignment === "top") {
                    offsetY = selectionBounds.top - bounds.top;
                }

                if (alignment === "center-vertical") {
                    offsetY = selectionBounds.centerY - bounds.centerY;
                }

                if (alignment === "bottom") {
                    offsetY = selectionBounds.bottom - bounds.bottom;
                }

                offsetObjects([object], offsetX, offsetY);
            });

            keepObjectsInsidePage(objects);
            clearTemporaryGuides();
            commitCanvasChange();
            showStatus("Elementos alineados.", "success");
        };

        const distributeSelection = (axis) => {
            const objects = getTransformableSelection(3);

            if (!objects) {
                return;
            }

            const isHorizontal = axis === "horizontal";
            const ordered = [...objects].sort((first, second) => {
                const firstBounds = getObjectBounds(first);
                const secondBounds = getObjectBounds(second);
                return (isHorizontal ? firstBounds.left : firstBounds.top) - (isHorizontal ? secondBounds.left : secondBounds.top);
            });
            const selectionBounds = getObjectsBounds(ordered);
            const totalSize = ordered.reduce((total, object) => {
                const bounds = getObjectBounds(object);
                return total + (isHorizontal ? bounds.width : bounds.height);
            }, 0);
            const availableSize = isHorizontal ? selectionBounds.width : selectionBounds.height;
            const gap = Math.max(0, (availableSize - totalSize) / (ordered.length - 1));
            let cursor = isHorizontal ? selectionBounds.left : selectionBounds.top;

            flushPendingHistory();
            ordered.forEach((object) => {
                const bounds = getObjectBounds(object);
                const size = isHorizontal ? bounds.width : bounds.height;
                const targetCenter = cursor + (size / 2);
                offsetObjects([object], isHorizontal ? targetCenter - bounds.centerX : 0, isHorizontal ? 0 : targetCenter - bounds.centerY);
                cursor += size + gap;
            });

            keepObjectsInsidePage(ordered);
            clearTemporaryGuides();
            commitCanvasChange();
            showStatus(`Elementos distribuidos ${isHorizontal ? "horizontalmente" : "verticalmente"}.`, "success");
        };

        const groupSelection = () => {
            const selected = getSelectedObject();
            const objects = getTransformableSelection();

            if (!selected || !objects || !isActiveSelection(selected)) {
                return;
            }

            flushPendingHistory();

            try {
                let group = null;

                if (typeof selected.toGroup === "function") {
                    group = selected.toGroup();
                } else if (fabric.Group) {
                    const bounds = getObjectsBounds(objects);
                    canvas.discardActiveObject();
                    objects.forEach((object) => canvas.remove(object));
                    group = new fabric.Group(objects, {
                        left: bounds.centerX,
                        top: bounds.centerY,
                        originX: "center",
                        originY: "center"
                    });
                    canvas.add(group);
                }

                if (!group) {
                    throw new Error("La agrupación no está disponible en esta versión del editor.");
                }

                assignObjectMetadata(group, "group");
                setObjectLocked(group, false);
                keepObjectsInsidePage([group]);
                canvas.setActiveObject(group);
                clearTemporaryGuides();
                commitCanvasChange();
                showStatus("Elementos agrupados.", "success");
            } catch (error) {
                showStatus(error.message || "No fue posible agrupar los elementos.", "error");
            }
        };

        const ungroupSelection = () => {
            const group = getSelectedObject();

            if (!isGroupObject(group) || isObjectLocked(group) || group?.data?.kind === "firmante") {
                return;
            }

            flushPendingHistory();

            try {
                let activeSelection = null;

                if (typeof group.toActiveSelection === "function") {
                    activeSelection = group.toActiveSelection();
                } else {
                    canvas.discardActiveObject();
                    const index = canvas.getObjects().indexOf(group);
                    const objects = group.removeAll();
                    canvas.remove(group);
                    canvas.insertAt(index, ...objects);
                    activeSelection = new fabric.ActiveSelection(objects, { canvas });
                }

                if (!activeSelection) {
                    throw new Error("La desagrupación no está disponible en esta versión del editor.");
                }

                canvas.setActiveObject(activeSelection);
                const objects = getSelectionObjects(activeSelection);
                keepObjectsInsidePage(objects);
                applyActiveSelectionLockState();
                clearTemporaryGuides();
                commitCanvasChange();
                showStatus("Grupo desagrupado.", "success");
            } catch (error) {
                showStatus(error.message || "No fue posible desagrupar los elementos.", "error");
            }
        };

        const addText = (content, kind = "text") => {
            const text = assignObjectMetadata(new fabric.Textbox(content, {
                width: 280,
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
            const objects = getEditableSelectionObjects(selected);

            if (!objects.length) {
                return;
            }

            flushPendingHistory();

            objects.forEach((object) => canvas.remove(object));

            canvas.discardActiveObject();
            commitCanvasChange();
            showStatus(`${objects.length > 1 ? "Elementos eliminados" : "Elemento eliminado"} del lienzo.`, "success");
        };

        const duplicateSelection = async () => {
            const selected = getSelectedObject();
            const objects = getEditableSelectionObjects(selected);

            if (!selected || !objects.length) {
                return;
            }

            try {
                if (isActiveSelection(selected)) canvas.discardActiveObject();
                const duplicates = await Promise.all(objects.map((object) => object.clone()));
                const prepareDuplicate = (duplicate, source) => {
                    const renewSignerKeys = object => {
                        if (object.data?.kind === "firmante") {
                            const previousKey = object.data.marcador;
                            const marker = "FIRMA_" + crypto.randomUUID().slice(0, 8).toUpperCase();
                            setObjectData(object, { marcador: marker, name: "Firmante · " + marker });
                            object.getObjects?.().forEach(child => {
                                if (previousKey && typeof child.text === "string" && child.text.startsWith(previousKey + "\n")) {
                                    child.set("text", marker + child.text.slice(previousKey.length));
                                }
                            });
                            object.set("dirty", true);
                        }
                        object.getObjects?.().forEach(renewSignerKeys);
                    };
                    renewSignerKeys(duplicate);
                    assignObjectMetadata(duplicate, source.data?.kind || inferObjectKind(source));
                    setObjectData(duplicate, { hidden: false });
                    setObjectLocked(duplicate, false);
                    duplicate.set({ visible: true });

                    if (isGroupObject(duplicate)) {
                        duplicate.getObjects?.().forEach((child) => {
                            assignObjectMetadata(child, child.data?.kind || inferObjectKind(child));
                            setObjectData(child, { hidden: false });
                            setObjectLocked(child, false);
                        });
                    }
                };

                duplicates.forEach((duplicate, index) => prepareDuplicate(duplicate, objects[index]));

                flushPendingHistory();
                canvas.add(...duplicates);

                if (duplicates.length === 1) {
                    fitObjectInsidePage(duplicates[0]);
                    const position = getNextElementPosition(duplicates[0], 0.4);
                    duplicates[0].set({ ...position, visible: true });
                    canvas.setActiveObject(duplicates[0]);
                } else {
                    offsetObjects(duplicates, 28, 28);
                    keepObjectsInsidePage(duplicates);
                    const duplicateSelection = new fabric.ActiveSelection(duplicates, { canvas });
                    canvas.setActiveObject(duplicateSelection);
                    applyActiveSelectionLockState();
                }

                commitCanvasChange();
                showStatus(`${duplicates.length > 1 ? "Elementos duplicados" : "Elemento duplicado"}.`, "success");
            } catch (error) {
                showStatus("No fue posible duplicar la selección.", "error");
            }
        };

        const normalizeSerializedCanvas = (serializedCanvas) => {
            const normalized = structuredClone(serializedCanvas || {});
            const normalizeObject = (object) => {
                if (!object || typeof object !== "object") return;

                // Fabric 7 registra IText con este nombre. Algunos JSON importados
                // usan FabricText aunque el objeto se creó como texto editable.
                if (object.type === "FabricText") {
                    object.type = "IText";
                    object.originX ??= "left";
                    object.originY ??= "top";
                }
                (object.objects || []).forEach(normalizeObject);
            };

            (normalized.objects || []).forEach(normalizeObject);
            return normalized;
        };

        const restoreSnapshot = async (snapshotText) => {
            const snapshot = JSON.parse(snapshotText);
            layout.validate(snapshot);
            state.isRestoring = true;

            try {
                // Dimensiones del JSON son autoridad. No recalcular presets históricos/importados.
                const format = snapshot.format || snapshot.pageFormat;
                state.format = paperFormats[format] ? format : "custom";
                state.orientation = snapshot.pageWidth > snapshot.pageHeight ? "landscape" : "portrait";
                state.pageWidth = snapshot.pageWidth;
                state.pageHeight = snapshot.pageHeight;
                state.showGrid = Boolean(snapshot.showGrid);
                state.snappingEnabled = snapshot.snappingEnabled !== false;
                state.gridSize = snapshot.gridSize ?? 24;
                state.snapToGrid = Boolean(snapshot.snapToGrid);
                formatSelect.value = state.format;
                orientationSelect.value = state.orientation;
                updatePaperSummary();
                applyCanvasViewport();
                await canvas.loadFromJSON(normalizeSerializedCanvas(snapshot.canvas));
                layout.applyCanvas(canvas);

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
                    const restoreChildren = (parent) => {
                        (parent.getObjects?.() || []).forEach((child) => {
                            if (!child.id) assignObjectMetadata(child, inferObjectKind(child));
                            setObjectLocked(child, isObjectLocked(child));
                            child.set("visible", !isObjectHidden(child));
                            restoreChildren(child);
                        });
                    };
                    restoreChildren(object);
                });

                state.backgroundObject = canvas.getObjects().find((object) => object.isBackground) || null;

                if (state.backgroundObject) {
                    lockBackground(state.backgroundObject);
                    sendObjectToBack(state.backgroundObject);
                }

                state.nextPlacementIndex = canvas.getObjects().filter((object) => !object.isBackground).length;
                state.placementDirectionX = 1;
                state.placementDirectionY = 1;
                state.lastPlacement = null;
                state.lastPlacement = getLastElementPosition();

                canvas.discardActiveObject();
                canvas.requestRenderAll();
                updateCanvasOverlay();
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
                if (root.querySelector("input:invalid")) throw Error("Revisa los campos numéricos antes de guardar.");
                const payload = {
                    schemaVersion: 4,
                    savedAt: new Date().toISOString(),
                    snapshot: layout.validate(JSON.parse(createSnapshot()))
                };

                window.localStorage.setItem(storageKey, JSON.stringify(payload));
                showStatus("Plantilla guardada temporalmente en este navegador.", "success");
            } catch (error) {
                showStatus(error.name === "QuotaExceededError"
                    ? "No fue posible guardar: las imágenes exceden el espacio local del navegador."
                    : error.message || "No fue posible guardar la plantilla.", "error");
            }
        };

        const replaceDocument = async (snapshot) => {
            await restoreSnapshot(JSON.stringify(snapshot));
            state.history = [createSnapshot()];
            state.historyIndex = 0;
            updateHistoryControls();
        };

        const newDocument = async () => {
            const blank = JSON.parse(createSnapshot());
            blank.format = "letter";
            blank.orientation = "portrait";
            blank.pageWidth = paperFormats.letter.width;
            blank.pageHeight = paperFormats.letter.height;
            blank.showGrid = false;
            blank.snappingEnabled = true;
            blank.gridSize = 24;
            blank.snapToGrid = false;
            blank.canvas.objects = [];
            blank.objectMetadata = [];
            await replaceDocument(blank);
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

        const bindNumericInput = (field, apply, { sync = updateProperties, selectionScoped = true } = {}) => {
            const begin = () => {
                const edit = { object: getSelectedObject(), selectionScoped, dirty: false, committing: false };
                numericEdits.set(field, edit);
                return edit;
            };
            const label = () => field.labels?.[0]?.childNodes[0]?.textContent.trim() || "Valor";
            const reset = () => {
                numericEdits.delete(field);
                field.removeAttribute("aria-invalid");
                sync();
                if (document.activeElement === field) begin();
            };
            const commit = (restoreInvalid = false) => {
                const edit = numericEdits.get(field);
                if (!edit?.dirty || edit.committing) return;
                const object = getSelectedObject();
                if (field.disabled || (selectionScoped && (edit.object !== object || !object
                    || object.isBackground || isObjectLocked(object) || isActiveSelection(object)))) {
                    reset();
                    return;
                }
                const value = field.valueAsNumber;
                if (field.value.trim() === "" || !Number.isFinite(value) || !field.checkValidity()) {
                    field.setAttribute("aria-invalid", "true");
                    const reason = field.validationMessage || "Escribe un número completo.";
                    if (restoreInvalid) reset();
                    showStatus(`${label()}: ${reason} No se aplicó el cambio.`, "error");
                    return;
                }
                edit.committing = true;
                try {
                    flushPendingHistory();
                    const result = apply(value);
                    if (result === false) { reset(); return; }
                    sync();
                    flushPendingHistory();
                    field.removeAttribute("aria-invalid");
                    const actual = field.valueAsNumber;
                    const adjusted = Number.isFinite(actual) && Math.abs(actual - value) > 0.01;
                    if (!result?.statusHandled) showStatus(adjusted
                        ? `${label()}: valor ajustado a ${field.value} para mantener el elemento dentro de la hoja.`
                        : `${label()}: valor aplicado ${field.value}.${result?.positionAdjusted ? " Posición ajustada para mantener el elemento dentro de la hoja." : ""}`, "success");
                } catch (error) {
                    reset();
                    showStatus(error.message || "No se pudo aplicar el valor numérico.", "error");
                } finally {
                    if (document.activeElement === field) begin();
                    else numericEdits.delete(field);
                }
            };
            const describedBy = new Set((field.getAttribute("aria-describedby") || "").split(/\s+/).filter(Boolean));
            describedBy.add(statusElement.id);
            field.setAttribute("aria-describedby", [...describedBy].join(" "));
            field.addEventListener("focus", begin);
            field.addEventListener("input", () => {
                const edit = numericEdits.get(field) || begin();
                edit.dirty = true;
                field.removeAttribute("aria-invalid");
            });
            field.addEventListener("change", () => commit(true));
            field.addEventListener("blur", () => { commit(true); numericEdits.delete(field); });
            field.addEventListener("keydown", event => {
                if (event.key === "Enter") { event.preventDefault(); commit(); }
                else if (event.key === "Escape") { event.preventDefault(); reset(); showStatus("Edición numérica cancelada; se conserva el valor anterior.", "info"); }
            });
        };

        const bindNumericProperty = (field, updateObject, constrain = true) => {
            bindNumericInput(field, value => {
                const selected = getSelectedObject();
                const before = { left: selected.left, top: selected.top };
                updateObject(selected, value);
                renderSelectedObject(constrain);
                return { positionAdjusted: field !== propertyFields.x && field !== propertyFields.y
                    && (Math.abs(selected.left - before.left) > 0.01 || Math.abs(selected.top - before.top) > 0.01) };
            });
        };

        const typographyChange = (field, action) => {
            const apply = () => {
                let o = getSelectedObject();
                if (!isTextObject(o) || isObjectLocked(o)) return false;
                if (!field.checkValidity() || (field.type === "number" && !field.value)) {
                    showStatus("Valor de texto inválido. Revisa los límites del control.", "error"); return false;
                }
                if (field === propertyFields.minFontSize && Number(field.value) > (o.data?.textLayout?.baseFontSize ?? o.fontSize)) {
                    showStatus("El mínimo no puede superar el tamaño base.", "error"); return false;
                }
                flushPendingHistory();
                if (!(o instanceof fabric.Textbox)) {
                    const old = o, index = canvas.getObjects().indexOf(old);
                    o = new fabric.Textbox(old.text, { ...old.toObject(["id", "data", "isBackground"]), type: "Textbox" });
                    canvas.remove(old); canvas.add(o); moveObjectTo(o, index); canvas.setActiveObject(o);
                }
                const p = layout.enableText(o);
                action(o, p);
                layout.applyText(o);
                canvas.requestRenderAll(); refreshEditorUi(); scheduleHistory();
                if (o.__textOverflow) {
                    showStatus("El texto no cabe al tamaño mínimo. Amplía su área: el contenido no se ocultó.", "error");
                    return { statusHandled: true };
                }
                if (!layout.hasFont(p.fontFamily)) {
                    showStatus(`Fuente ${p.fontFamily} no instalada: se usa el fallback ${layout.resolveFont(p.fontFamily)}. Revisa la vista previa.`, "info");
                    return { statusHandled: true };
                }
            };
            if (field.type === "number") bindNumericInput(field, apply);
            else field.addEventListener("change", apply);
        };
        typographyChange(propertyFields.fontFamily, (o, p) => { p.fontFamily = propertyFields.fontFamily.value; });
        typographyChange(propertyFields.textAlign, (o, p) => { p.textAlign = propertyFields.textAlign.value; });
        typographyChange(propertyFields.bold, o => o.set("fontWeight", propertyFields.bold.checked ? "bold" : "normal"));
        typographyChange(propertyFields.italic, o => o.set("fontStyle", propertyFields.italic.checked ? "italic" : "normal"));
        typographyChange(propertyFields.underline, o => o.set("underline", propertyFields.underline.checked));
        typographyChange(propertyFields.opacity, o => o.set("opacity", Number(propertyFields.opacity.value)));
        typographyChange(propertyFields.lineHeight, o => o.set("lineHeight", Number(propertyFields.lineHeight.value)));
        typographyChange(propertyFields.charSpacing, o => o.set("charSpacing", Number(propertyFields.charSpacing.value)));
        typographyChange(propertyFields.textTransform, (o, p) => { p.textTransform = propertyFields.textTransform.value; });
        typographyChange(propertyFields.autoFit, (o, p) => { p.autoFit = propertyFields.autoFit.checked; });
        typographyChange(propertyFields.autoCenter, (o, p) => { p.autoCenter = propertyFields.autoCenter.checked; });
        typographyChange(propertyFields.minFontSize, (o, p) => { p.minFontSize = Number(propertyFields.minFontSize.value); });

        [pageWidthInput, pageHeightInput].forEach(field => bindNumericInput(field, () => {
            const width = layout.mmToPt(layout.finite(Number(pageWidthInput.value), 25.4, 705.55, "Ancho (mm)"));
            const height = layout.mmToPt(layout.finite(Number(pageHeightInput.value), 25.4, 705.55, "Alto (mm)"));
            flushPendingHistory();
            state.format = "custom"; state.pageWidth = width; state.pageHeight = height;
            state.orientation = width > height ? "landscape" : "portrait";
            formatSelect.value = "custom"; orientationSelect.value = state.orientation;
            applyPageSize(); scheduleHistory();
        }, { sync: updatePaperSummary, selectionScoped: false }));
        bindNumericInput(gridSpacingInput, () => {
            const value = layout.finite(Number(gridSpacingInput.value), 5, 100, "Cuadrícula (pt)");
            flushPendingHistory(); state.gridSize = value; updateCanvasOverlay(); scheduleHistory();
        }, { sync: updateCanvasOverlay, selectionScoped: false });
        snapGridInput.addEventListener("change", () => {
            flushPendingHistory(); state.snapToGrid = snapGridInput.checked; scheduleHistory();
        });

        bindNumericProperty(propertyFields.x, (object, value) => object.set("left", value));
        bindNumericProperty(propertyFields.y, (object, value) => object.set("top", value));
        bindNumericProperty(propertyFields.width, (object, value) => {
            if (object.data?.textLayout) {
                object.data.textLayout.boxWidth = Math.max(1, object.width + (value - object.getScaledWidth()) / Math.abs(object.scaleX || 1)); layout.applyText(object); return;
            }
            if (object.width) {
                const stroke = object.strokeWidth || 0;
                object.set("scaleX", Math.max(0.0001, (value - (object.strokeUniform ? stroke : 0)) / (object.width + (object.strokeUniform ? 0 : stroke))));
                if (["firmante", "qr"].includes(object.data?.kind)) object.set("scaleY", object.scaleX);
            }
        });
        bindNumericProperty(propertyFields.height, (object, value) => {
            if (object.data?.textLayout) {
                object.data.textLayout.boxHeight = Math.max(1, object.height + (value - object.getScaledHeight()) / Math.abs(object.scaleY || 1)); layout.applyText(object); return;
            }
            if (object.height) {
                const stroke = object.strokeWidth || 0;
                object.set("scaleY", Math.max(0.0001, (value - (object.strokeUniform ? stroke : 0)) / (object.height + (object.strokeUniform ? 0 : stroke))));
                if (["firmante", "qr"].includes(object.data?.kind)) object.set("scaleX", object.scaleY);
            }
        });
        bindNumericProperty(propertyFields.rotation, (object, value) => object.set("angle", value));
        bindNumericProperty(propertyFields.fontSize, (object, value) => {
            if (isTextObject(object)) {
                object.set("fontSize", clamp(value, 1, 160));
                if (object.data?.textLayout) {
                    const p = object.data.textLayout;
                    p.baseFontSize = value; p.minFontSize = Math.min(p.minFontSize, value); layout.applyText(object);
                }
            }
        }, false);

        propertyFields.text.addEventListener("input", () => {
            const selected = getSelectedObject();

            if (!isTextObject(selected) || isObjectLocked(selected)) {
                return;
            }

            selected.set("text", propertyFields.text.value);
            if (selected.data?.textLayout) { selected.data.textLayout.sourceText = propertyFields.text.value; layout.applyText(selected); }
            renderSelectedObject(false);
        });

        propertyFields.color.addEventListener("input", () => {
            const selected = getSelectedObject();

            if (!isTextObject(selected) || isObjectLocked(selected)) {
                return;
            }

            selected.set("fill", propertyFields.color.value);
            renderSelectedObject(false);
        });

        canvas.on({
            "selection:created": () => {
                applyActiveSelectionLockState();
                refreshEditorUi();
            },
            "selection:updated": () => {
                applyActiveSelectionLockState();
                refreshEditorUi();
            },
            "selection:cleared": () => {
                clearTemporaryGuides();
                refreshEditorUi();
            },
            "object:moving": ({ target }) => {
                if (state.snappingEnabled) {
                    snapMovingSelection(target);
                } else {
                    constrainTransformedSelection(target);
                    clearTemporaryGuides();
                }
            },
            "object:scaling": ({ target }) => {
                if (target?.data?.kind === "firmante") {
                    const scale = Math.min(Math.abs(target.scaleX), Math.abs(target.scaleY));
                    target.set({ scaleX: scale, scaleY: scale });
                }
                constrainTransformedSelection(target);
                clearTemporaryGuides();
            },
            "object:rotating": ({ target }) => {
                constrainTransformedSelection(target);
                clearTemporaryGuides();
            },
            "object:added": () => {
                refreshEditorUi();
                scheduleHistory();
            },
            "object:modified": ({ target }) => {
                if (state.snappingEnabled) {
                    snapMovingSelection(target);
                }
                constrainTransformedSelection(target);
                clearTemporaryGuides();
                refreshEditorUi();
                scheduleHistory();
            },
            "object:removed": () => {
                refreshEditorUi();
                scheduleHistory();
            },
            "text:changed": ({ target }) => {
                if (target?.data?.textLayout) { target.data.textLayout.sourceText = target.text; layout.applyText(target); }
                refreshEditorUi();
                scheduleHistory();
            }
        });

        canvas.on("mouse:up", () => clearTemporaryGuides());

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
            flushPendingHistory();
            state.format = formatSelect.value;
            applyPageSize();
            scheduleHistory();
            showStatus("Formato de hoja actualizado.", "success");
        });

        orientationSelect.addEventListener("change", () => {
            flushPendingHistory();
            if (state.format === "custom" && state.orientation !== orientationSelect.value)
                [state.pageWidth, state.pageHeight] = [state.pageHeight, state.pageWidth];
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
        document.getElementById("saveTemplate").addEventListener("click", () => {
            if (window.SistemaDocumentosPlantillasApi?.isReady) {
                window.SistemaDocumentosPlantillasApi.saveCurrent();
                return;
            }

            saveTemplate();
        });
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
        toggleGridButton.addEventListener("click", () => {
            flushPendingHistory();
            state.showGrid = !state.showGrid;
            updateCanvasOverlay();
            scheduleHistory();
            showStatus(state.showGrid ? "Cuadrícula activada." : "Cuadrícula ocultada.", "success");
        });
        toggleSnappingButton.addEventListener("click", () => {
            flushPendingHistory();
            state.snappingEnabled = !state.snappingEnabled;
            clearTemporaryGuides();
            updateCanvasOverlay();
            scheduleHistory();
            showStatus(state.snappingEnabled ? "Alineación automática activada." : "Alineación automática desactivada.", "success");
        });
        selectionActionButtons.alignLeft.addEventListener("click", () => alignSelection("left"));
        selectionActionButtons.alignCenterHorizontal.addEventListener("click", () => alignSelection("center-horizontal"));
        selectionActionButtons.alignRight.addEventListener("click", () => alignSelection("right"));
        selectionActionButtons.alignTop.addEventListener("click", () => alignSelection("top"));
        selectionActionButtons.alignCenterVertical.addEventListener("click", () => alignSelection("center-vertical"));
        selectionActionButtons.alignBottom.addEventListener("click", () => alignSelection("bottom"));
        selectionActionButtons.distributeHorizontal.addEventListener("click", () => distributeSelection("horizontal"));
        selectionActionButtons.distributeVertical.addEventListener("click", () => distributeSelection("vertical"));
        selectionActionButtons.groupSelection.addEventListener("click", groupSelection);
        selectionActionButtons.ungroupSelection.addEventListener("click", ungroupSelection);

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

        window.initializeInstitutionalEditor?.({
            root, canvas, fabric, state, showStatus, getSelectedObject,
            assignObjectMetadata, setObjectData, setObjectLocked, isObjectLocked,
            fitObjectInsidePage, keepObjectsInsidePage, getNextElementPosition,
            flushPendingHistory, commitCanvasChange, createSnapshot, restoreSnapshot,
            addText, imageFromUrl, readFileAsDataUrl, bindNumericInput, setNumericFieldValue
        });
        window.initializeSignerEditor?.({
            root, canvas, fabric, state, showStatus, getSelectedObject, assignObjectMetadata,
            setObjectData, isObjectLocked, fitObjectInsidePage, keepObjectsInsidePage,
            getNextElementPosition, flushPendingHistory, commitCanvasChange
        });
        applyPageSize();
        refreshEditorUi();
        window.requestAnimationFrame(fitCanvas);
        restoreSavedTemplate().then(() => {
            window.SistemaDocumentosPlantillasApi?.initialize({
                root, state, showStatus, createSnapshot, replaceDocument, newDocument
            });
        });
    };

    // Las fuentes incluidas se cargan antes de dibujar para que Fabric mida el texto con la fuente real.
    const startEditor = () => {
        const layout = window.DocumentoLayout;
        layout?.fillFontSelect(document.getElementById("propertyFontFamily"));
        (layout ? layout.ensureFonts().catch(() => {}) : Promise.resolve()).finally(initializeEditor);
    };
    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", startEditor);
    } else {
        startEditor();
    }
})();
