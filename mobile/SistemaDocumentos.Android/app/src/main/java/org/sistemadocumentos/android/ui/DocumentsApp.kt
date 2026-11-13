package org.sistemadocumentos.android.ui

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.*
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.*
import androidx.compose.material3.pulltorefresh.PullToRefreshBox
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.testTagsAsResourceId
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import org.sistemadocumentos.android.data.dto.*
import org.sistemadocumentos.android.data.security.EmissionStatus
import org.sistemadocumentos.android.navigation.Destination
import kotlinx.coroutines.launch

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun DocumentsApp(vm: DocumentsViewModel) {
    val state by vm.state.collectAsStateWithLifecycle()
    val profile by vm.profile.collectAsStateWithLifecycle()
    val emissionStatus by vm.emissionStatus.collectAsStateWithLifecycle()
    val drawer = rememberDrawerState(DrawerValue.Closed)
    val scope = rememberCoroutineScope()
    val focus = LocalFocusManager.current
    val mustChange = profile?.debeCambiarPassword == true
    val menu = buildList {
        if (profile?.read == true && !mustChange) addAll(listOf(Destination.HOME, Destination.DOCUMENTS, Destination.STATS))
        add(Destination.SCAN)
        if (profile?.issue == true && !mustChange) addAll(listOf(Destination.GENERATE, Destination.LOTS))
        if (profile?.admin == true && profile?.institutionalAccess == true && !mustChange) add(Destination.SIGNERS)
        add(Destination.PROFILE)
    }
    BackHandler(enabled = drawer.isOpen || state.busy || state.screen.parent() != null) {
        when {
            drawer.isOpen -> scope.launch { drawer.close() }
            state.busy -> Unit // Do not abandon an official emission with an uncertain response.
            else -> { focus.clearFocus(); vm.back() }
        }
    }
    ModalNavigationDrawer(drawerState = drawer, drawerContent = {
        ModalDrawerSheet {
            Column(Modifier.fillMaxWidth().verticalScroll(rememberScrollState()).padding(bottom = 16.dp)) {
            Text("Sistema Documentos", style = MaterialTheme.typography.titleLarge, modifier = Modifier.padding(24.dp))
            menu.forEach { to -> NavigationDrawerItem(label = { Text(to.title) }, selected = state.screen.menuDestination() == to,
                onClick = { if (!state.busy) { focus.clearFocus(); vm.navigate(to); scope.launch { drawer.close() } } }, modifier = Modifier.padding(horizontal = 12.dp)) }
            }
        }
    }) {
        Scaffold(topBar = { TopAppBar(title = { Text(if (mustChange) "Actualizar contraseña" else state.screen.title, maxLines = 1, overflow = TextOverflow.Ellipsis) },
            navigationIcon = { Row {
                if (state.screen.parent() != null) TextButton(enabled = !state.busy, onClick = { focus.clearFocus(); vm.back() }) { Text("Volver") }
                TextButton(enabled = !state.busy, onClick = { focus.clearFocus(); scope.launch { drawer.open() } }) { Text("Menú") }
            } }) }) { inset ->
            Column(Modifier.fillMaxSize().padding(inset)) {
                if (state.busy) LinearProgressIndicator(Modifier.fillMaxWidth())
                state.message?.let { message ->
                    Surface(color = MaterialTheme.colorScheme.secondaryContainer, modifier = Modifier.fillMaxWidth().semantics { liveRegion = LiveRegionMode.Polite }) {
                        Column(Modifier.padding(12.dp)) { Text(message); TextButton(onClick = vm::dismiss) { Text("Entendido") } }
                    }
                }
                when {
                    !state.ready -> Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) { CircularProgressIndicator() }
                    mustChange -> ProfileScreen(vm, profile, true, state.busy)
                    profile == null && state.screen != Destination.SCAN -> LoginScreen(vm, state.busy) { vm.navigate(Destination.SCAN) }
                    else -> when (state.screen) {
                        Destination.HOME, Destination.STATS -> DashboardScreen(vm, state, profile)
                        Destination.DOCUMENTS -> SearchScreen(vm, state)
                        Destination.DETAIL -> DetailScreen(vm, state)
                        Destination.PDF -> state.pdf?.let { PdfScreen(it, vm.container.pdf) }
                        Destination.SCAN -> ValidationScreen(vm, state, profile)
                        Destination.GENERATE -> GenerationScreen(vm, state, emissionStatus)
                        Destination.LOTS, Destination.LOT -> LotsScreen(vm, state)
                        Destination.SIGNERS, Destination.SIGNER -> SignersScreen(vm, state)
                        Destination.PROFILE -> ProfileScreen(vm, profile, false, state.busy)
                    }
                }
            }
        }
    }
}

@Composable private fun Page(content: @Composable ColumnScope.() -> Unit) {
    Column(Modifier.fillMaxSize().imePadding().verticalScroll(rememberScrollState()).padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp), content = content)
}
@Composable private fun Panel(title: String, content: @Composable ColumnScope.() -> Unit) {
    Card(Modifier.fillMaxWidth()) { Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Text(title, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold); content()
    } }
}
@Composable private fun Field(label: String, value: String, enabled: Boolean = true, password: Boolean = false, onChange: (String) -> Unit) {
    OutlinedTextField(value = value, onValueChange = onChange, label = { Text(label) }, enabled = enabled,
        modifier = Modifier.fillMaxWidth().testTag(label).semantics { testTagsAsResourceId = true }, singleLine = true, visualTransformation = if (password) PasswordVisualTransformation() else androidx.compose.ui.text.input.VisualTransformation.None,
        keyboardOptions = KeyboardOptions(keyboardType = if (password) KeyboardType.Password else KeyboardType.Text))
}
@Composable private fun Action(label: String, enabled: Boolean = true, onClick: () -> Unit) {
    Button(onClick = onClick, enabled = enabled, modifier = Modifier.fillMaxWidth()) { Text(label) }
}
@Composable private fun Empty(text: String = "Sin resultados. Actualiza o revisa los filtros.") { Text(text, style = MaterialTheme.typography.bodyMedium) }
@Composable private fun Confirm(title: String, text: String, cancel: () -> Unit, action: () -> Unit) {
    AlertDialog(onDismissRequest = cancel, title = { Text(title) }, text = { Text(text) },
        confirmButton = { TextButton(onClick = action) { Text("Confirmar") } }, dismissButton = { TextButton(onClick = cancel) { Text("Volver") } })
}

@Composable private fun LoginScreen(vm: DocumentsViewModel, busy: Boolean, public: () -> Unit) {
    // Credentials intentionally not rememberSaveable: never serialize the password into activity state.
    var email by remember { mutableStateOf("") }
    var password by remember { mutableStateOf("") }
    var url by remember { mutableStateOf(vm.container.apiUrl) }
    Page {
        Text("Gestión documental institucional", style = MaterialTheme.typography.headlineSmall)
        Panel("Conexión segura") {
            Field("URL HTTPS de la API", url, !busy) { url = it }
            Text("Configura la API, no la dirección Web. El certificado debe ser confiable y coincidir con el servidor.")
            Action("Guardar servidor", !busy) { vm.configure(url) }
            LocalNetworkPermission()
        }
        Panel("Iniciar sesión") {
            Field("Correo", email, !busy) { email = it }
            Field("Contraseña", password, !busy, true) { password = it }
            Action("Entrar", !busy && vm.container.apiUrl.isNotBlank()) { vm.login(email, password); password = "" }
            TextButton(onClick = vm::restoreSession, enabled = !busy && vm.container.apiUrl.isNotBlank()) { Text("Reintentar conexión / sesión") }
        }
        TextButton(onClick = public, enabled = !busy && vm.container.apiUrl.isNotBlank()) { Text("Consultar documento sin iniciar sesión") }
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable private fun DashboardScreen(vm: DocumentsViewModel, state: MobileState, profile: Profile?) {
    var year by rememberSaveable { mutableStateOf(state.dashboardFilters["anio"].orEmpty()) }
    if (profile?.read != true) { Page { Empty("Tu cuenta no tiene acceso a estadísticas ni documentos. Puedes validar un QR y consultar tu perfil."); profile?.let { Text(it.institutionalScope) } }; return }
    PullToRefreshBox(isRefreshing = state.busy, onRefresh = { vm.dashboard() }) {
        Page {
            Field("Año (opcional)", year, !state.busy) { year = it }
            Action("Actualizar resumen", !state.busy) { vm.dashboard(if (year.isBlank()) emptyMap() else mapOf("anio" to year)) }
            state.dashboard?.let { data ->
                Panel("Resumen del servidor") {
                    listOf("Generados" to data.generados, "Vigentes" to data.vigentes, "Vencidos" to data.vencidos,
                        "Cancelados" to data.cancelados, "Revocados" to data.revocados, "Validados QR" to data.documentosValidadosQr,
                        "Intentos QR" to data.intentosQr, "Consultas QR exitosas" to data.validacionesQrExitosas).forEach { (name, total) ->
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) { Text(name); Text(total.toString(), fontWeight = FontWeight.Bold) }
                    }
                    data.constancias?.let { total ->
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) { Text("Constancias generadas"); Text(total.toString(), fontWeight = FontWeight.Bold) }
                    } ?: Text("Constancias generadas: dato no disponible en la API.")
                }
                if (state.screen == Destination.STATS) {
                    listOf("Por tipo" to data.porTipo, "Por curso" to data.porCurso, "Por evento" to data.porEvento, "Por año" to data.porAnio, "Por firmante" to data.porFirmante).forEach { (name, groups) ->
                        Panel(name) { if (groups.isEmpty()) Empty() else groups.forEach { group ->
                            Text("${group.etiqueta}: ${group.total}")
                            LinearProgressIndicator(progress = { (group.total.toFloat() / (groups.maxOfOrNull { it.total } ?: 1).coerceAtLeast(1)).coerceIn(0f, 1f) }, modifier = Modifier.fillMaxWidth())
                        } }
                    }
                }
                Panel("Últimos documentos") { if (data.ultimosDocumentos.isEmpty()) Empty() else data.ultimosDocumentos.forEach { row ->
                    TextButton(enabled = !state.busy, onClick = { vm.openDocument(row.id) }) { Text("${row.folio} · ${row.nombre.orEmpty()} · ${row.estado}") }
                } }
                Panel("Actividad reciente") { data.actividad.forEach { Text("${it.fechaUtc.take(19)} · ${it.modulo} · ${it.accion} · ${it.resultado}") } }
            } ?: Empty("Actualiza para obtener el resumen autorizado de la API.")
        }
    }
}

@Composable private fun SearchScreen(vm: DocumentsViewModel, state: MobileState) {
    var filters by rememberSaveable { mutableStateOf(state.filters) }
    var expanded by rememberSaveable { mutableStateOf(false) }
    Page {
        Field("Nombre", filters["nombre"].orEmpty(), !state.busy) { filters = filters + ("nombre" to it) }
        Field("Folio", filters["folio"].orEmpty(), !state.busy) { filters = filters + ("folio" to it) }
        TextButton(onClick = { expanded = !expanded }) { Text(if (expanded) "Ocultar filtros" else "Más filtros") }
        if (expanded) listOf("curso" to "Curso", "evento" to "Evento", "anio" to "Año", "firmante" to "Firmante", "lote" to "Lote (UUID)", "fecha" to "Fecha (AAAA-MM-DD)", "tipo" to "Tipo", "institucion" to "Institución", "estado" to "Estado: Vigente / Vencido / Cancelado / Revocado").forEach { (key, label) ->
            Field(label, filters[key].orEmpty(), !state.busy) { filters = filters + (key to it) }
        }
        Action("Buscar", !state.busy) { vm.search(filters) }
        TextButton(enabled = !state.busy, onClick = { filters = emptyMap(); vm.search(emptyMap()) }) { Text("Limpiar filtros") }
        state.search?.let { data ->
            Text("${data.total} resultados · página ${data.pagina} · 25 por página")
            if (data.elementos.isEmpty()) Empty()
            data.elementos.forEach { row -> Panel(row.folio) {
                Text(row.nombre.orEmpty()); Text("${row.tipo} · ${row.institucion}"); Text("${row.estado} · ${row.fechaUtc.take(10)}")
                TextButton(onClick = { vm.openDocument(row.id) }, enabled = !state.busy) { Text("Abrir documento") }
            } }
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                TextButton(onClick = { vm.search(state.filters, data.pagina - 1) }, enabled = !state.busy && data.pagina > 1) { Text("Anterior") }
                TextButton(onClick = { vm.search(state.filters, data.pagina + 1) }, enabled = !state.busy && data.pagina * data.tamano < data.total) { Text("Siguiente") }
            }
        }
    }
}

@Composable private fun DetailScreen(vm: DocumentsViewModel, state: MobileState) {
    Page { state.document?.let { doc ->
        Panel(doc.folio) {
            Text("${doc.tipoDocumento} · ${doc.estado}"); Text(doc.propietario)
            state.institution?.let { Text("Institución: $it") }
            Text("Emisión: ${doc.emitidoEn}"); Text("Vigencia: ${doc.venceEl ?: "Sin vencimiento"}")
            Text("Plantilla: ${doc.plantilla} · v${doc.versionPlantilla}")
            doc.datos.orEmpty().forEach { Text("${it.clave}: ${it.valor.orEmpty()}") }
        }
        Panel("Firmas aplicadas") {
            if (!state.signaturesLoaded) {
                Empty("Las firmas aún no se han consultado. Actualiza el detalle para comprobarlas.")
                TextButton(enabled = !state.busy, onClick = { vm.openDocument(doc.id) }) { Text("Actualizar detalle") }
            } else if (state.signatures.isEmpty()) Empty("Este documento no tiene firmantes asociados.")
            state.signatures.forEach { Text("${it.nombre} · ${it.cargo}\n${it.institucion} · firma v${it.versionFirma}") }
        }
        Action("Ver / descargar PDF", !state.busy, vm::downloadPdf)
        Action("Validar documento", !state.busy, vm::validateDocument)
        Text("El PDF es el archivo oficial persistido por el servidor; se descarga a caché privada.")
    } ?: Empty() }
}

@Composable private fun ValidationScreen(vm: DocumentsViewModel, state: MobileState, profile: Profile?) {
    var value by rememberSaveable { mutableStateOf("") }
    var kind by rememberSaveable { mutableStateOf("codigo") }
    var camera by remember { mutableStateOf(false) }
    Page {
        LocalNetworkPermission()
        Panel("Consulta pública") {
            Text("El QR solo identifica el documento. La API confirma su estado; no se abren enlaces externos.")
            Action(if (camera) "Cerrar cámara" else "Escanear QR", !state.busy) { camera = !camera }
            if (camera) QrCamera(onResult = { camera = false; value = it; kind = "qr"; vm.validate(it, "qr") })
            Row { TextButton(onClick = { kind = "codigo" }) { Text("Código") }; TextButton(onClick = { kind = "qr" }) { Text("URL QR") }
                if (profile?.read == true) TextButton(onClick = { kind = "folio" }) { Text("Folio") } }
            Field(when (kind) { "qr" -> "URL completa del QR"; "folio" -> "Folio (consulta autorizada)"; else -> "Código de validación" }, value, !state.busy) { value = it }
            Action("Consultar", !state.busy && value.isNotBlank()) { vm.validate(value, kind) }
            if (profile == null) Text("Sin sesión se admiten código y QR seguro. El folio no se ofrece como búsqueda pública enumerable.")
        }
        state.validation?.let { result -> Panel(if (result.esValido) "Documento válido" else "Documento no válido") {
            Text("Resultado: ${result.resultado}"); result.folio?.let { Text("Folio: $it") }
            result.estado?.let { Text("Estado: $it") }; result.institucion?.let { Text("Institución: $it") }
            result.tipoDocumento?.let { Text("Tipo: $it") }; result.emitidoEn?.let { Text("Emisión: $it") }; result.venceEl?.let { Text("Vigencia: $it") }
            Text("Solo se muestra la información pública que permite la API.")
        } }
    }
}

@Composable private fun GenerationScreen(vm: DocumentsViewModel, state: MobileState, emissionStatus: EmissionStatus) {
    var confirm by remember { mutableStateOf(false) }
    if (emissionStatus != EmissionStatus.AVAILABLE) {
        Page {
            Panel("Emisión pendiente de confirmación") {
                Text(if (emissionStatus == EmissionStatus.SENDING) "Esperando confirmación del servidor." else
                    "La operación anterior puede haberse completado. No se puede preparar ni emitir otro documento hasta revisarla.")
                Text("El bloqueo se conserva al cerrar sesión y al reiniciar la aplicación. Puedes consultar documentos y solicitar la revisión de la emisión anterior.")
                Action("Consultar emisión pendiente", !state.busy && emissionStatus == EmissionStatus.UNRESOLVED) { vm.recoverEmission() }
            }
        }
        return
    }
    Page {
        Text("Emisión oficial desde plantilla publicada. Android no calcula folio, QR, firma ni PDF.")
        state.publications.forEach { pub -> OutlinedButton(onClick = { vm.selectPublication(pub) }, enabled = !state.busy, modifier = Modifier.fillMaxWidth()) {
            Text("${pub.plantilla} · v${pub.version}${if (state.publication?.id == pub.id) " ✓" else ""}")
        } }
        if (state.publications.isEmpty()) Empty("No hay publicaciones disponibles para tu cuenta.")
        state.publication?.let { pub ->
            Panel("${pub.tipoDocumento} · datos") {
                pub.variables.filter { !it.automatica }.forEach { variable ->
                    Field("${variable.clave}${if (variable.obligatoria) " *" else ""} · ${variable.tipo}", state.values[variable.clave].orEmpty(), !state.busy) { vm.value(variable.clave, it) }
                    variable.descripcion?.let { Text(it, style = MaterialTheme.typography.bodySmall) }
                }
                Text("Automáticas: ${pub.variables.filter { it.automatica }.joinToString { it.clave }}")
            }
            Action("Revisar y preparar datos", !state.busy, vm::prepare)
            if (state.preparation != null) Panel("Revisión antes de emitir") {
                state.values.forEach { (key, value) -> Text("$key: $value") }
                Text("Revisión de datos, no PDF oficial. El servidor valida la preparación y genera el PDF al confirmar.")
                Action("Confirmar emisión", !state.busy) { confirm = true }
            }
        }
    }
    if (confirm) Confirm("Emitir documento", "Esta acción crea un documento real. Si se interrumpe, la app consultará al servidor para recuperar esta operación sin preparar otro documento.", { confirm = false }) { confirm = false; vm.issue() }
}

@Composable private fun LotsScreen(vm: DocumentsViewModel, state: MobileState) {
    var action by remember { mutableStateOf<String?>(null) }
    Page {
        if (state.screen == Destination.LOTS) {
            Action("Actualizar lotes", !state.busy) { vm.navigate(Destination.LOTS) }
            if (state.lots.isEmpty()) Empty()
            state.lots.forEach { lot -> Panel("${lot.plantilla} · v${lot.version}") {
                Text("${lot.estado} · ${lot.exitosas}/${lot.total} generados")
                Action("Consultar lote", !state.busy) { vm.openLot(lot.id) }
            } }
        } else state.lot?.let { lot ->
            Action("Actualizar seguimiento", !state.busy) { vm.openLot(lot.id, lot.pagina) }
            Panel("${lot.plantilla} · ${lot.estado}") {
                Text("${lot.porcentaje}% · ${lot.exitosas} generados / ${lot.total}")
                LinearProgressIndicator(progress = { (lot.porcentaje / 100).toFloat().coerceIn(0f, 1f) }, modifier = Modifier.fillMaxWidth())
                Text("Pendientes ${lot.pendientes} · procesando ${lot.procesando}\nFallidas ${lot.fallidas} · canceladas ${lot.canceladas}")
                Text("El servidor procesa el lote. Consulta actualizada cada 4 segundos.")
                if (lot.estado == "Procesando") Action("Pausar lote", !state.busy) { action = "pausar" }
                if (lot.estado in listOf("Preparado", "Pausado")) Action("Reanudar lote", !state.busy) { action = "reanudar" }
                if (lot.estado in listOf("Preparado", "Procesando", "Pausado")) Action("Cancelar lote", !state.busy) { action = "cancelar" }
                if (lot.reintentables > 0) Action("Reintentar errores", !state.busy) { action = "reintentar" }
            }
            lot.filas.forEach { row -> Panel("Fila ${row.fila} · ${row.estado}") {
                Text(row.nombre); row.folio?.let { Text(it) }; row.error?.let { Text(it) }
                row.documentoId?.let { id -> TextButton(onClick = { vm.openDocument(id) }, enabled = !state.busy) { Text("Abrir documento") } }
            } }
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                TextButton(onClick = { vm.openLot(lot.id, lot.pagina - 1) }, enabled = !state.busy && lot.pagina > 1) { Text("Anterior") }
                Text("${lot.pagina}/${lot.paginas}")
                TextButton(onClick = { vm.openLot(lot.id, lot.pagina + 1) }, enabled = !state.busy && lot.pagina < lot.paginas) { Text("Siguiente") }
            }
        }
    }
    action?.let { current -> Confirm("${current.replaceFirstChar { it.uppercase() }} lote", "La API confirma permisos y estado. Los documentos ya emitidos no se borran ni se cancelan por cancelar el lote.", { action = null }) { action = null; vm.lotAction(current) } }
}

@Composable private fun SignersScreen(vm: DocumentsViewModel, state: MobileState) {
    var filter by rememberSaveable { mutableStateOf("") }
    var confirm by remember { mutableStateOf(false) }
    Page {
        if (state.screen == Destination.SIGNERS) {
            Field("Buscar firmante / cargo / institución", filter) { filter = it }
            Action("Actualizar firmantes", !state.busy) { vm.navigate(Destination.SIGNERS) }
            state.signers.filter { "${it.nombreCompleto} ${it.cargo} ${it.institucion}".contains(filter, true) }.forEach { signer -> Panel(signer.nombreCompleto) {
                Text("${signer.cargo} · ${signer.institucion}"); Text(if (signer.activo) "Activo" else "Inactivo")
                Action("Detalle del firmante", !state.busy) { vm.openSigner(signer) }
            } }
            if (state.signers.isEmpty()) Empty()
        } else state.signer?.let { signer ->
            Panel(signer.nombreCompleto) {
                Text(signer.cargo); Text(signer.institucion)
                Text("${if (signer.activo) "Activo" else "Inactivo"} · ${if (signer.vigente) "Vigente" else "No vigente"}")
                Action(if (signer.activo) "Desactivar firmante" else "Activar firmante", !state.busy) { confirm = true }
            }
            Panel("Firma / sello privados") {
                if (signer.firmas.isEmpty()) Empty("Sin imágenes registradas.")
                signer.firmas.forEach { signature ->
                    Action("Ver firma v${signature.numero}", !state.busy) { vm.signerImage(signature.id, false) }
                    if (signature.tieneSello) Action("Ver sello v${signature.numero}", !state.busy) { vm.signerImage(signature.id, true) }
                }
                state.image?.let { Image(bitmap = it.asImageBitmap(), contentDescription = "Recurso privado del firmante", modifier = Modifier.fillMaxWidth().heightIn(max = 300.dp)) }
            }
            Text("Esta gestión no modifica las firmas aplicadas a documentos históricos. Versiones y reemplazos avanzados permanecen en Web.")
        }
    }
    if (confirm) Confirm("Cambiar estado", "La API aplicará las reglas del firmante. No modifica los documentos históricos.", { confirm = false }) { confirm = false; vm.signerState() }
}

@Composable private fun ProfileScreen(vm: DocumentsViewModel, profile: Profile?, mustChange: Boolean, busy: Boolean) {
    var actual by remember { mutableStateOf("") }; var new by remember { mutableStateOf("") }; var confirmation by remember { mutableStateOf("") }
    var logout by remember { mutableStateOf(false) }
    Page {
        if (profile != null) {
            Panel("Cuenta") { Text(profile.email); Text(profile.roles.joinToString()); Text(profile.institutionalScope); Text("Servidor: ${vm.container.apiUrl}"); LocalNetworkPermission() }
            Panel(if (mustChange) "Cambio obligatorio" else "Cambiar contraseña") {
                Text("Usa al menos 12 caracteres, mayúsculas, minúsculas, un número y un símbolo. La API confirma las reglas vigentes.")
                Field("Contraseña actual", actual, !busy, true) { actual = it }
                Field("Nueva contraseña", new, !busy, true) { new = it }
                Field("Confirmar contraseña", confirmation, !busy, true) { confirmation = it }
                Action("Actualizar contraseña", !busy) { vm.password(actual, new, confirmation); actual = ""; new = ""; confirmation = "" }
            }
            Action("Cerrar sesión", !busy) { logout = true }
        } else Empty("Sin sesión. Vuelve a Inicio para ingresar.")
    }
    if (logout) Confirm("Cerrar sesión", "Se revocarán las sesiones de esta cuenta, también en otros dispositivos y Web. Se limpia la sesión local y la caché privada.", { logout = false }) { logout = false; vm.logout() }
}
