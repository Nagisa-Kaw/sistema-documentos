(() => {
    const integration = {
        isReady: false,
        initialize
    };
    window.SistemaDocumentosPlantillasApi = integration;

    function initialize(editor) {
        const canManage = editor.root.dataset.canManage === 'true';
        const apiBaseUrl = String(editor.root.dataset.apiBaseUrl || "").replace(/\/$/, "");
        const elements = {
            newButton: document.getElementById("newTemplate"),
            newVersionButton: document.getElementById("saveNewVersion"),
            publishButton: document.getElementById("publishTemplateVersion"),
            templateSelect: document.getElementById("storedTemplateSelect"),
            versionSelect: document.getElementById("storedVersionSelect"),
            openButton: document.getElementById("openStoredTemplate"),
            apiState: document.getElementById("templateApiState"),
            persistenceBadge: document.getElementById("templatePersistenceBadge"),
            templateForm: document.getElementById("newTemplateForm"),
            templateName: document.getElementById("newTemplateName"),
            templateDescription: document.getElementById("newTemplateDescription"),
            templateError: document.getElementById("newTemplateError"),
            templateSubmit: document.getElementById("createTemplateSubmit"),
            versionForm: document.getElementById("newVersionForm"),
            versionNumber: document.getElementById("newVersionNumber"),
            documentType: document.getElementById("newVersionDocumentType"),
            institution: document.getElementById("newVersionInstitution"),
            versionNotes: document.getElementById("newVersionNotes"),
            versionError: document.getElementById("newVersionError"),
            versionSubmit: document.getElementById("createVersionSubmit")
        };
        const state = {
            templates: [],
            versions: [],
            variables: [],
            institutions: [], documentTypes: [],
            currentTemplateId: null,
            currentVersion: null,
            pendingVersionNumber: null,
            busy: false
        };

        integration.saveCurrent = saveCurrent;
        let evolution = null;
        const historyButton = document.getElementById('templateHistory');
        historyButton.addEventListener('click', async () => {
            try {
                document.getElementById('templateHistoryError').textContent = '';
                document.getElementById('templateEvolutionForm').hidden = true;
                const versions = await request(`/api/plantillas/${state.currentTemplateId}/versiones`);
                state.versions = versions;
                document.getElementById('templateHistoryRows').innerHTML = versions.map(v => `<tr><td>v${v.numero}<br>${escapeHtml(new Date(v.creadoEn + (v.creadoEn.endsWith('Z') ? '' : 'Z')).toLocaleString('es-MX'))}</td><td>${escapeHtml(v.autor || v.creadoPorUsuarioId || 'Autor histórico')}</td><td>${v.publicada ? (v.activa ? 'Publicada · activa' : 'Publicada · inactiva') : 'Borrador'}</td><td>${escapeHtml(v.notasCambio || '')}</td><td><div class="d-flex flex-wrap gap-1"><button class="btn btn-light btn-sm" type="button" data-evolution="abrir" data-number="${v.numero}">Abrir</button><button class="btn btn-outline-primary btn-sm" type="button" data-evolution="clonar" data-number="${v.numero}">Duplicar</button><button class="btn btn-outline-secondary btn-sm" type="button" data-evolution="restaurar" data-number="${v.numero}">Restaurar</button></div></td></tr>`).join('');
                if (!canManage) document.querySelectorAll('#templateHistoryRows [data-evolution]:not([data-evolution="abrir"])').forEach(button => button.hidden = true);
                showModal('templateHistoryModal');
            } catch (e) { editor.showStatus(e.message, 'error'); }
        });
        document.getElementById('templateHistoryRows').addEventListener('click', async event => {
            const button = event.target.closest('[data-evolution]'); if (!button || state.busy) return;
            try {
                const number = Number(button.dataset.number), id = state.currentTemplateId;
                if (button.dataset.evolution === 'abrir') {
                    elements.versionSelect.value = String(number); hideModal('templateHistoryModal'); await openSelectedVersion(); return;
                }
                const source = await request(`/api/plantillas/${id}/versiones/${number}`);
                evolution = { id, source, action: button.dataset.evolution, latest: Math.max(...state.versions.map(v => v.numero)) };
                const clone = evolution.action === 'clonar';
                document.getElementById('templateEvolutionTitle').textContent = `${clone ? 'Duplicar' : 'Restaurar'} versión ${number}`;
                document.getElementById('templateEvolutionLabel').textContent = clone ? 'Nombre de la nueva plantilla' : 'Motivo de restauración';
                const input = document.getElementById('templateEvolutionValue'); input.maxLength = clone ? 150 : 1000; input.minLength = clone ? 1 : 3;
                input.value = clone ? ('Copia de ' + (state.templates.find(t => t.id === id)?.nombre || 'plantilla').replace(/^(?:Copia de\s+)+/i, '')).slice(0,150) : '';
                document.getElementById('templateEvolutionForm').hidden = false; input.focus();
            } catch (e) { document.getElementById('templateHistoryError').textContent = e.message; }
        });
        document.getElementById('templateEvolutionForm').addEventListener('submit', async event => {
            event.preventDefault(); if (!evolution || state.busy) return;
            const button = document.getElementById('templateEvolutionSubmit'); setBusy(true, button);
            try {
                const value = document.getElementById('templateEvolutionValue').value.trim();
                const payload = evolution.action === 'clonar' ? { nombre: value, disenoRecursoEsperadoId: evolution.source.disenoRecursoId } :
                    { motivo: value, ultimaVersionEsperada: evolution.latest, disenoRecursoEsperadoId: evolution.source.disenoRecursoId };
                const result = await request(`/api/plantillas/${evolution.id}/versiones/${evolution.source.numero}/${evolution.action}`, { method: 'POST', body: JSON.stringify(payload) });
                hideModal('templateHistoryModal'); await refreshTemplates(result.plantillaId);
                elements.versionSelect.value = String(result.numero); await openSelectedVersion();
                editor.showStatus(`Borrador v${result.numero} creado; revisa antes de publicar.`, 'success');
            } catch (e) { document.getElementById('templateHistoryError').textContent = e.message; }
            finally { setBusy(false, button); }
        });
        integration.previewDesign = (diseno, valores) => request("/api/plantillas/preview-oficio", { method: "POST", body: JSON.stringify({ diseno, valores,
            institucionVersionId: state.currentVersion?.institucionVersionId || Number(elements.institution.value) }) });
        bindEvents();
        updateActions();
        loadInitialData();

        async function request(path, options = {}) {
            const { headers: extraHeaders, ...requestOptions } = options;
            const method = (options.method || "GET").toUpperCase();
            const response = await SistemaDocsUI.fetch(`${apiBaseUrl}${path}`, {
                credentials: "include",
                headers: {
                    ...(options.body ? { "Content-Type": "application/json" } : {}),
                    ...(method !== "GET" ? { "X-SistemaDocs-Request": "1" } : {}),
                    ...(extraHeaders || {})
                },
                ...requestOptions
            });
            const contentType = response.headers.get("content-type") || "";
            const body = contentType.includes("json") ? await response.json() : await response.text();
            if (!response.ok) {
                const message = body?.detail || body?.title || `La API respondió ${response.status}.`;
                const error = new Error(message);
                error.status = response.status;
                throw error;
            }
            return body;
        }

        async function loadInitialData() {
            setApiState("Conectando con la API…", "loading");
            try {
                const [variables, documentTypes, institutions, templates] = await Promise.all([
                    request("/api/catalogos/variables"),
                    request("/api/catalogos/tipos-documento"),
                    request("/api/catalogos/instituciones-versiones"),
                    request("/api/plantillas")
                ]);
                state.variables = variables;
                state.institutions = institutions; state.documentTypes = documentTypes;
                fillCatalog(elements.institution, institutions, "No hay instituciones disponibles");
                filterDocumentTypes();
                state.templates = templates;
                renderTemplates();
                integration.isReady = true;
                setApiState("API y MySQL disponibles", "success");
                updateActions();
                const query = new URLSearchParams(location.search);
                if (query.has("plantilla")) {
                    const id = Number(query.get("plantilla")); elements.templateSelect.value = String(id);
                    await loadVersions(id);
                    if (query.has("version")) { elements.versionSelect.value = query.get("version"); await openSelectedVersion(); }
                }
            } catch (error) {
                integration.isReady = false;
                setApiState("API no disponible; continúa el guardado local", "error");
                editor.showStatus(`No se pudo conectar con la API: ${error.message}`, "error");
                updateActions();
            }
        }

        function bindEvents() {
            elements.institution.addEventListener('change', filterDocumentTypes);
            elements.newButton.addEventListener("click", () => {
                hideError(elements.templateError);
                elements.templateForm.reset();
                showModal("newTemplateModal");
                window.setTimeout(() => elements.templateName.focus(), 200);
            });
            elements.templateForm.addEventListener("submit", createTemplate);
            elements.versionForm.addEventListener("submit", createVersion);
            elements.templateSelect.addEventListener("change", async () => {
                const id = Number(elements.templateSelect.value) || null;
                await loadVersions(id);
            });
            elements.versionSelect.addEventListener("change", updateActions);
            elements.openButton.addEventListener("click", openSelectedVersion);
            elements.newVersionButton.addEventListener("click", () => openVersionModal(getNextVersionNumber()));
            elements.publishButton.addEventListener("click", publishCurrentVersion);
        }

        function filterDocumentTypes() {
            const institution = state.institutions.find(x => String(x.id) === elements.institution.value);
            const selected = elements.documentType.value;
            fillCatalog(elements.documentType, state.documentTypes.filter(x => x.institucionId === institution?.institucionId), 'Sin tipos activos para esta institución');
            if ([...elements.documentType.options].some(x => x.value === selected)) elements.documentType.value = selected;
        }

        async function createTemplate(event) {
            event.preventDefault();
            hideError(elements.templateError);
            const name = elements.templateName.value.trim();
            if (!name) return showError(elements.templateError, "Escribe un nombre para la plantilla.");
            setBusy(true, elements.templateSubmit);
            try {
                const created = await request("/api/plantillas", {
                    method: "POST",
                    body: JSON.stringify({ nombre: name, descripcion: elements.templateDescription.value.trim() || null })
                });
                const chosenMode = document.getElementById("newTemplateMode").value;
                if (chosenMode !== (editor.root.dataset.editorMode || "visual")) {
                    location.assign((chosenMode === "oficio-v1" ? "/Plantillas/Oficios" : "/Plantillas") + "?plantilla=" + created.id);
                    return;
                }
                await editor.newDocument();
                await refreshTemplates(created.id);
                state.currentTemplateId = created.id;
                state.currentVersion = null;
                hideModal("newTemplateModal");
                updatePersistenceBadge();
                editor.showStatus(`Plantilla “${created.nombre}” creada. Diseña el lienzo y guarda la versión 1.`, "success");
            } catch (error) {
                showError(elements.templateError, error.message);
            } finally {
                setBusy(false, elements.templateSubmit);
                updateActions();
            }
        }

        async function openVersionModal(number) {
            if (!state.currentTemplateId) {
                editor.showStatus("Crea o selecciona una plantilla antes de guardar una versión.", "error");
                return;
            }
            setBusy(true);
            try {
                // Otro administrador puede haber versionado/desactivado un catálogo
                // mientras el editor estaba abierto. No cambiar la institución de origen sin avisar.
                const [institutions, documentTypes] = await Promise.all([
                    request('/api/catalogos/instituciones-versiones'), request('/api/catalogos/tipos-documento')
                ]);
                state.institutions = institutions; state.documentTypes = documentTypes;
                const institutionId = String(state.currentVersion?.institucionVersionId || elements.institution.value);
                const typeId = String(state.currentVersion?.tipoDocumentoId || elements.documentType.value);
                fillCatalog(elements.institution, institutions, 'No hay instituciones disponibles');
                if (institutions.some(x => String(x.id) === institutionId)) elements.institution.value = institutionId;
                else if (state.currentVersion) elements.institution.value = '';
                filterDocumentTypes();
                if ([...elements.documentType.options].some(x => x.value === typeId)) elements.documentType.value = typeId;
                hideError(elements.versionError);
                elements.versionNumber.value = number;
                elements.versionNotes.value = "";
                state.pendingVersionNumber = number;
                showModal("newVersionModal");
            } catch (error) {
                editor.showStatus(`No se pudieron actualizar los catálogos: ${error.message}`, 'error');
            } finally { setBusy(false); updateActions(); }
        }

        async function createVersion(event) {
            event.preventDefault();
            hideError(elements.versionError);
            if (!elements.documentType.value || !elements.institution.value) {
                return showError(elements.versionError, "Selecciona un tipo de documento y una institución.");
            }
            setBusy(true, elements.versionSubmit);
            try {
                const snapshot = currentSnapshot();
                const created = await request(`/api/plantillas/${state.currentTemplateId}/versiones`, {
                    method: "POST",
                    body: JSON.stringify({
                        numero: state.pendingVersionNumber,
                        tipoDocumentoId: Number(elements.documentType.value),
                        institucionVersionId: Number(elements.institution.value),
                        anchoPt: snapshot.pageWidth,
                        altoPt: snapshot.pageHeight,
                        notasCambio: elements.versionNotes.value.trim() || null,
                        diseno: snapshot,
                        variables: associatedVariables(snapshot)
                    })
                });
                state.currentVersion = created;
                await loadVersions(state.currentTemplateId, created.numero);
                hideModal("newVersionModal");
                updatePersistenceBadge();
                editor.showStatus(`Versión ${created.numero} guardada en MySQL y almacenamiento JSON.`, "success");
            } catch (error) {
                showError(elements.versionError, error.message);
            } finally {
                setBusy(false, elements.versionSubmit);
                updateActions();
            }
        }

        async function saveCurrent() {
            if (!canManage) {
                editor.showStatus("Tu rol permite consultar y hacer una vista previa, pero no guardar plantillas en la API.", "info");
                return false;
            }
            if (!integration.isReady) {
                editor.showStatus("La API no está disponible. El botón conserva el guardado local mientras vuelve la conexión.", "error");
                return;
            }
            if (!state.currentTemplateId) {
                showModal("newTemplateModal");
                editor.showStatus("Primero asigna un nombre a la plantilla.", "info");
                return;
            }
            if (!state.currentVersion) {
                if (state.versions.length) {
                    editor.showStatus("Abre la versión que deseas editar o usa “Nueva versión” para conservar la existente.", "info");
                    return;
                }
                openVersionModal(1);
                return;
            }
            if (state.currentVersion.publicada) {
                editor.showStatus("La versión publicada es inmutable. Usa “Nueva versión” para guardar cambios.", "error");
                return;
            }

            setBusy(true);
            try {
                const snapshot = currentSnapshot();
                const updated = await request(`/api/plantillas/${state.currentTemplateId}/versiones/${state.currentVersion.numero}/diseno`, {
                    method: "PUT",
                    body: JSON.stringify({ diseno: snapshot })
                });
                await request(`/api/plantillas/${state.currentTemplateId}/versiones/${state.currentVersion.numero}/variables`, {
                    method: "PUT",
                    body: JSON.stringify({ variables: associatedVariables(snapshot) })
                });
                state.currentVersion = updated;
                await loadVersions(state.currentTemplateId, updated.numero);
                updatePersistenceBadge();
                editor.showStatus(`Versión ${updated.numero} actualizada correctamente.`, "success");
                return true;
            } catch (error) {
                editor.showStatus(`No se pudo guardar: ${error.message}`, "error");
                return false;
            } finally {
                setBusy(false);
            }
        }

        async function openSelectedVersion() {
            const templateId = Number(elements.templateSelect.value);
            const number = Number(elements.versionSelect.value);
            if (!templateId || !number) return;
            setBusy(true, elements.openButton);
            try {
                const [version, design] = await Promise.all([
                    request(`/api/plantillas/${templateId}/versiones/${number}`),
                    request(`/api/plantillas/${templateId}/versiones/${number}/diseno`)
                ]);
                const mode = design.editorMode || "visual";
                if (mode !== (editor.root.dataset.editorMode || "visual")) {
                    location.assign((mode === "oficio-v1" ? "/Plantillas/Oficios" : "/Plantillas") + `?plantilla=${templateId}&version=${number}`);
                    return;
                }
                await editor.replaceDocument(design);
                state.currentTemplateId = templateId;
                state.currentVersion = version;
                updatePersistenceBadge();
                updateActions();
                editor.showStatus(`Plantilla cargada desde la API · versión ${number}.`, "success");
            } catch (error) {
                editor.showStatus(`No se pudo abrir la versión: ${error.message}`, "error");
            } finally {
                setBusy(false, elements.openButton);
            }
        }

        async function publishCurrentVersion() {
            if (!state.currentTemplateId || !state.currentVersion || state.currentVersion.publicada) return;
            setBusy(true, elements.publishButton);
            try {
                const saved = await saveCurrent();
                if (!saved) return;
                const publication = await request(`/api/plantillas/${state.currentTemplateId}/versiones/${state.currentVersion.numero}/publicar`, { method: "POST" });
                state.currentVersion = { ...state.currentVersion, publicada: true, activa: publication.activa };
                await loadVersions(state.currentTemplateId, state.currentVersion.numero);
                updatePersistenceBadge();
                editor.showStatus(`Versión ${state.currentVersion.numero} publicada. Ya quedó disponible para documentos futuros.`, "success");
            } catch (error) {
                editor.showStatus(`No se pudo publicar: ${error.message}`, "error");
            } finally {
                setBusy(false, elements.publishButton);
            }
        }

        async function refreshTemplates(selectedId) {
            state.templates = await request("/api/plantillas");
            renderTemplates(selectedId);
            await loadVersions(selectedId);
        }

        function renderTemplates(selectedId = null) {
            elements.templateSelect.innerHTML = '<option value="">Diseño local sin asociar</option>';
            state.templates.forEach(template => {
                const option = document.createElement("option");
                option.value = template.id;
                option.textContent = template.nombre;
                elements.templateSelect.append(option);
            });
            if (selectedId) elements.templateSelect.value = String(selectedId);
        }

        async function loadVersions(templateId, selectedNumber = null) {
            state.versions = [];
            elements.versionSelect.innerHTML = '<option value="">Sin versiones</option>';
            elements.versionSelect.disabled = true;
            state.currentTemplateId = templateId;
            state.currentVersion = null;
            if (!templateId) return updateActions();
            try {
                state.versions = await request(`/api/plantillas/${templateId}/versiones`);
                if (state.versions.length) {
                    elements.versionSelect.innerHTML = "";
                    state.versions.forEach(version => {
                        const option = document.createElement("option");
                        option.value = version.numero;
                        option.textContent = `Versión ${version.numero}${version.publicada ? " · Publicada" : " · Borrador"}`;
                        elements.versionSelect.append(option);
                    });
                    elements.versionSelect.disabled = false;
                    elements.versionSelect.value = String(selectedNumber || state.versions[0].numero);
                    if (selectedNumber) {
                        state.currentVersion = await request(`/api/plantillas/${templateId}/versiones/${selectedNumber}`);
                    }
                }
            } catch (error) {
                editor.showStatus(`No se pudieron listar las versiones: ${error.message}`, "error");
            }
            updateActions();
        }

        function associatedVariables(snapshot) {
            const keys = new Set();
            if (snapshot.editorMode === "oficio-v1") {
                for (const match of JSON.stringify(snapshot.oficio).matchAll(/\{\{\s*([A-Z0-9_]+)\s*\}\}/gi)) keys.add(match[1].toUpperCase());
            }
            const inspect = value => {
                if (!value || typeof value !== "object") return;
                if (typeof value.text === "string") {
                    for (const match of value.text.matchAll(/\{\{([A-Z0-9_]+)\}\}/gi)) keys.add(match[1].toUpperCase());
                }
                const configured = String(value.data?.variable || "").match(/\{\{([A-Z0-9_]+)\}\}/i);
                if (configured) keys.add(configured[1].toUpperCase());
                (value.objects || []).forEach(inspect);
            };
            (snapshot.canvas?.objects || []).forEach(inspect);
            return state.variables
                .filter(variable => keys.has(variable.clave.toUpperCase()))
                .map(variable => ({ variableId: variable.id, obligatoria: true, valorPredeterminado: null }));
        }

        function currentSnapshot() {
            if (document.querySelector("#templateEditor input:invalid")) throw Error("Corrige los valores inválidos antes de guardar.");
            const snapshot = JSON.parse(editor.createSnapshot());
            return snapshot.editorMode === "oficio-v1" ? window.OficioLayout.validate(snapshot) : window.DocumentoLayout.validate(snapshot);
        }

        function getNextVersionNumber() {
            return Math.max(0, ...state.versions.map(version => version.numero)) + 1;
        }

        function updateActions() {
            const online = integration.isReady && !state.busy;
            historyButton.textContent = canManage ? 'Historial / Duplicar / Restaurar' : 'Historial de versiones';
            const selectedNumber = Number(elements.versionSelect.value);
            historyButton.disabled = !online || !state.currentTemplateId || !state.versions.length;
            elements.newButton.disabled = !online || !canManage;
            elements.openButton.disabled = !online || !state.currentTemplateId || !selectedNumber;
            elements.newVersionButton.disabled = !online || !canManage || !state.currentTemplateId;
            elements.publishButton.disabled = !online || !canManage || !state.currentVersion || state.currentVersion.publicada;
        }

        function updatePersistenceBadge() {
            const template = state.templates.find(value => value.id === state.currentTemplateId);
            if (!template) {
                elements.persistenceBadge.innerHTML = '<i class="fa-solid fa-cloud"></i> Sin guardar en API';
                elements.persistenceBadge.classList.remove("is-saved", "is-published");
                return;
            }
            const suffix = state.currentVersion ? ` · v${state.currentVersion.numero}${state.currentVersion.publicada ? " publicada" : ""}` : " · sin versión";
            elements.persistenceBadge.innerHTML = `<i class="fa-solid fa-circle-check" aria-hidden="true"></i> ${escapeHtml(template.nombre)}${suffix}`;
            elements.persistenceBadge.classList.toggle("is-published", Boolean(state.currentVersion?.publicada));
            elements.persistenceBadge.classList.toggle("is-saved", !state.currentVersion?.publicada);
        }

        function setBusy(busy, sourceButton = null) {
            state.busy = busy;
            if (sourceButton) sourceButton.disabled = busy;
            updateActions();
        }

        function setApiState(message, type) {
            elements.apiState.className = `template-api-state is-${type}`;
            elements.apiState.innerHTML = '<span class="template-api-dot"></span>' + escapeHtml(message);
        }

        function fillCatalog(select, values, emptyText) {
            select.innerHTML = "";
            if (!values.length) {
                const option = document.createElement("option");
                option.textContent = emptyText;
                option.value = "";
                select.append(option);
                return;
            }
            values.forEach(value => {
                const option = document.createElement("option");
                option.value = value.id;
                option.textContent = value.detalle ? `${value.nombre} (${value.detalle})` : value.nombre;
                select.append(option);
            });
        }

        function showModal(id) {
            window.bootstrap?.Modal.getOrCreateInstance(document.getElementById(id)).show();
        }

        function hideModal(id) {
            window.bootstrap?.Modal.getOrCreateInstance(document.getElementById(id)).hide();
        }

        function showError(element, message) {
            element.textContent = SistemaDocsUI.message(message);
            element.hidden = false;
        }

        function hideError(element) {
            element.textContent = "";
            element.hidden = true;
        }

        function escapeHtml(value) {
            const container = document.createElement("div");
            container.textContent = value;
            return container.innerHTML;
        }
    }
})();
