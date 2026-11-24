package org.sistemadocumentos.android.ui

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.*
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.selection.selectable
import androidx.compose.ui.semantics.Role
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.ui.graphics.vector.ImageVector
import org.sistemadocumentos.android.BuildConfig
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
        if (profile != null) add(Destination.PROFILE)
        add(Destination.SETTINGS)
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
            Column(Modifier.padding(24.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                BrandMark(); Text("Sistema Documentos", style = MaterialTheme.typography.titleLarge)
                Text(profile?.email ?: "Tu institución, más cerca", style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                if (BuildConfig.TECHNICAL_SETTINGS) EnvironmentBadge()
            }
            menu.forEach { to -> NavigationDrawerItem(icon = { Icon(DocsIcons.forDestination(to), null) }, label = { Text(to.title) }, selected = state.screen.menuDestination() == to,
                onClick = { if (!state.busy) { focus.clearFocus(); vm.navigate(to); scope.launch { drawer.close() } } }, modifier = Modifier.padding(horizontal = 12.dp)) }
            }
        }
    }) {
        val primary = listOf(Destination.HOME, Destination.DOCUMENTS, Destination.SCAN, Destination.PROFILE).filter { it in menu }
        Scaffold(containerColor = MaterialTheme.colorScheme.background,
            bottomBar = { if (profile != null && !mustChange) NavigationBar(containerColor = MaterialTheme.colorScheme.surfaceContainerLow) {
                primary.forEach { to -> NavigationBarItem(selected = state.screen.menuDestination() == to,
                    enabled = !state.busy, onClick = { focus.clearFocus(); vm.navigate(to) },
                    icon = { Icon(DocsIcons.forDestination(to), null) }, label = { Text(if (to == Destination.SCAN) "Validar" else to.title) }) }
            } },
            floatingActionButton = { if (profile?.issue == true && !mustChange && state.screen == Destination.HOME)
                ExtendedFloatingActionButton(onClick = { vm.navigate(Destination.GENERATE) }, icon = { Icon(DocsIcons.Add, null) }, text = { Text("Generar") }) },
            topBar = { TopAppBar(colors = TopAppBarDefaults.topAppBarColors(containerColor = MaterialTheme.colorScheme.background),
                title = { Column {
                    Text(if (mustChange) "Actualizar contraseña" else if (profile == null && state.screen == Destination.HOME) "SistemaDocs" else state.screen.title, maxLines = 1, overflow = TextOverflow.Ellipsis)
                    if (profile != null) Text("Espacio institucional", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                } },
                navigationIcon = { Row {
                    if (state.screen.parent() != null) IconButton(enabled = !state.busy, onClick = { focus.clearFocus(); vm.back() }) { Icon(DocsIcons.Back, "Volver") }
                    IconButton(enabled = !state.busy, onClick = { focus.clearFocus(); scope.launch { drawer.open() } }) { Icon(DocsIcons.Menu, "Menú") }
                } }, actions = { IconButton(enabled = !state.busy, onClick = { vm.navigate(Destination.SETTINGS) }) { Icon(DocsIcons.Settings, "Ajustes") } }) }) { inset ->
            Column(Modifier.fillMaxSize().padding(inset)) {
                if (state.busy) LinearProgressIndicator(Modifier.fillMaxWidth())
                state.message?.let { message ->
                    Surface(shape = MaterialTheme.shapes.medium, color = MaterialTheme.colorScheme.secondaryContainer, modifier = Modifier.padding(horizontal = 16.dp, vertical = 8.dp).fillMaxWidth().semantics { liveRegion = LiveRegionMode.Polite }) {
                        Column(Modifier.padding(12.dp)) { Text(message); TextButton(onClick = vm::dismiss) { Text("Entendido") } }
                    }
                }
                when {
                    !state.ready -> Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) { CircularProgressIndicator() }
                    mustChange -> ProfileScreen(vm, profile, true, state.busy)
                    state.screen == Destination.SETTINGS -> SettingsScreen(vm, state)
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
                        Destination.SETTINGS -> SettingsScreen(vm, state)
                        Destination.PROFILE -> ProfileScreen(vm, profile, false, state.busy)
                    }
                }
            }
        }
    }
}

@Composable private fun Page(content: @Composable ColumnScope.() -> Unit) {
    Column(Modifier.fillMaxSize().imePadding().verticalScroll(rememberScrollState()).padding(horizontal = 20.dp, vertical = 12.dp).padding(bottom = 88.dp), verticalArrangement = Arrangement.spacedBy(20.dp), content = content)
}
@Composable private fun Panel(title: String, content: @Composable ColumnScope.() -> Unit) {
    Card(Modifier.fillMaxWidth(), colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surfaceContainerLow)) {
        Column(Modifier.padding(20.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                Surface(color = MaterialTheme.colorScheme.secondary, shape = CircleShape, modifier = Modifier.width(4.dp).height(22.dp)) {}
                Text(title, style = MaterialTheme.typography.titleMedium, modifier = Modifier.weight(1f))
            }
            content()
        }
    }
}
@Composable private fun BrandMark() {
    Surface(shape = RoundedCornerShape(20.dp), color = MaterialTheme.colorScheme.primary, modifier = Modifier.size(64.dp)) {
        Box(contentAlignment = Alignment.Center) { Icon(DocsIcons.Document, null, modifier = Modifier.size(32.dp)) }
    }
}
@Composable private fun EnvironmentBadge() {
    Surface(shape = CircleShape, color = MaterialTheme.colorScheme.tertiaryContainer) {
        Text(BuildConfig.ENVIRONMENT, style = MaterialTheme.typography.labelMedium, modifier = Modifier.padding(horizontal = 12.dp, vertical = 6.dp))
    }
}
@Composable private fun Intro(eyebrow: String, title: String, text: String, icon: ImageVector = DocsIcons.Document) {
    Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Icon(icon, null, tint = MaterialTheme.colorScheme.secondary, modifier = Modifier.size(20.dp))
            Text(eyebrow.uppercase(), style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.secondary)
        }
        Text(title, style = MaterialTheme.typography.headlineSmall)
        Text(text, style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
    }
}
@Composable private fun StatusBadge(text: String) {
    Surface(shape = CircleShape, color = MaterialTheme.colorScheme.secondaryContainer) {
        Text(text, style = MaterialTheme.typography.labelMedium, modifier = Modifier.padding(horizontal = 12.dp, vertical = 6.dp))
    }
}
@Composable private fun Field(label: String, value: String, enabled: Boolean = true, password: Boolean = false, onChange: (String) -> Unit) {
    OutlinedTextField(value = value, onValueChange = onChange, label = { Text(label) }, enabled = enabled,
        modifier = Modifier.fillMaxWidth().testTag(label).semantics { testTagsAsResourceId = true }, singleLine = true, visualTransformation = if (password) PasswordVisualTransformation() else androidx.compose.ui.text.input.VisualTransformation.None,
        shape = MaterialTheme.shapes.small, keyboardOptions = KeyboardOptions(keyboardType = if (password) KeyboardType.Password else if (label == "Correo") KeyboardType.Email else KeyboardType.Text))
}
@Composable private fun Action(label: String, enabled: Boolean = true, onClick: () -> Unit) {
    Button(onClick = onClick, enabled = enabled, modifier = Modifier.fillMaxWidth().heightIn(min = 52.dp), contentPadding = PaddingValues(16.dp)) { Text(label) }
}
@Composable private fun Empty(text: String = "Sin resultados. Actualiza o revisa los filtros.") {
    Column(Modifier.fillMaxWidth().padding(vertical = 24.dp), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(12.dp)) {
        Icon(DocsIcons.Document, null, tint = MaterialTheme.colorScheme.outline, modifier = Modifier.size(40.dp))
        Text(text, style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
    }
}
@Composable private fun Confirm(title: String, text: String, cancel: () -> Unit, action: () -> Unit) {
    AlertDialog(onDismissRequest = cancel, title = { Text(title) }, text = { Text(text) },
        confirmButton = { TextButton(onClick = action) { Text("Confirmar") } }, dismissButton = { TextButton(onClick = cancel) { Text("Volver") } })
}

@Composable private fun LoginScreen(vm: DocumentsViewModel, busy: Boolean, public: () -> Unit) {
    // Credentials intentionally not rememberSaveable: never serialize the password into activity state.
    var email by remember { mutableStateOf("") }
    var password by remember { mutableStateOf("") }
    val configured = vm.container.apiUrl.isNotBlank()
    Page {
        Spacer(Modifier.height(8.dp)); BrandMark()
        Intro("SistemaDocs · Mobile 2.0", "Tus documentos.\nSiempre a tu alcance.", "Consulta, genera y valida documentos con el respaldo de tu institución.")
        if (BuildConfig.TECHNICAL_SETTINGS) EnvironmentBadge()
        if (!configured) Panel("Servicio pendiente de activación") {
            Text("La institución aún debe habilitar el servicio de esta versión. Cuando esté disponible, podrás entrar con tu cuenta sin configurar nada.")
            Text("Solicita a tu institución la versión habilitada de SistemaDocs.", style = MaterialTheme.typography.bodySmall)
        }
        Panel("Iniciar sesión") {
            Field("Correo", email, !busy && configured) { email = it }
            Field("Contraseña", password, !busy && configured, true) { password = it }
            Action("Entrar", !busy && configured && email.isNotBlank() && password.isNotBlank()) { vm.login(email, password); password = "" }
            Text("Usa la cuenta que te proporcionó tu institución.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            TextButton(onClick = vm::restoreSession, enabled = !busy && configured) { Text("Reintentar conexión / sesión") }
        }
        OutlinedButton(onClick = public, enabled = !busy && configured, modifier = Modifier.fillMaxWidth().heightIn(min = 52.dp)) {
            Icon(DocsIcons.Scan, null); Spacer(Modifier.width(10.dp)); Text("Consultar documento sin iniciar sesión")
        }
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Icon(DocsIcons.Lock, null, modifier = Modifier.size(16.dp), tint = MaterialTheme.colorScheme.secondary)
            Text("Conexión segura · Acceso institucional", style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
        }
    }
}

@Composable private fun SettingsScreen(vm: DocumentsViewModel, state: MobileState) {
    val appearance = LocalAppearance.current
    val changeAppearance = LocalChangeAppearance.current
    var technical by rememberSaveable { mutableStateOf(false) }
    var url by remember { mutableStateOf(vm.container.apiUrl) }
    Page {
        Intro("A tu manera", "Ajustes", "Personaliza tu espacio y consulta la disponibilidad del servicio.", DocsIcons.Settings)
        Panel("Apariencia") {
            Appearance.entries.forEach { option ->
                Row(Modifier.fillMaxWidth().selectable(selected = appearance == option, role = Role.RadioButton, onClick = { changeAppearance(option) }).padding(vertical = 4.dp), verticalAlignment = Alignment.CenterVertically) {
                    RadioButton(selected = appearance == option, onClick = null); Text(option.label)
                }
            }
        }
        Panel("Servicio institucional") {
            StatusBadge(if (vm.container.apiUrl.isBlank()) "Pendiente de activación" else "Servicio integrado")
            Text("No necesitas introducir direcciones ni instalar certificados para usar la versión institucional.")
            state.connection?.let { Text(it, modifier = Modifier.semantics { liveRegion = LiveRegionMode.Polite }) }
            Action("Comprobar conexión", !state.busy) { vm.checkConnection() }
        }
        Panel("Acerca de SistemaDocs") {
            Text("Mobile ${BuildConfig.VERSION_NAME}")
            Text("Tus permisos y tu institución determinan los documentos disponibles. Para recuperar tu cuenta, contacta con tu administrador.")
        }
        if (BuildConfig.TECHNICAL_SETTINGS) {
            TextButton(onClick = { technical = !technical }) { Text(if (technical) "Cerrar herramientas de desarrollo" else "Herramientas de desarrollo") }
            if (technical) Panel("Conexión segura") {
                EnvironmentBadge()
                Text("Solo para personal técnico. Esta configuración no aparece en la versión de producción.")
                Field("URL HTTPS de la API", url, !state.busy) { url = it }
                Action("Guardar servidor", !state.busy) { vm.configure(url) }
                LocalNetworkPermission()
            }
        }
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable private fun DashboardScreen(vm: DocumentsViewModel, state: MobileState, profile: Profile?) {
    var year by rememberSaveable { mutableStateOf(state.dashboardFilters["anio"].orEmpty()) }
    if (profile?.read != true) { Page { Empty("Tu cuenta no tiene acceso a estadísticas ni documentos. Puedes validar un QR y consultar tu perfil."); profile?.let { Text(it.institutionalScope) } }; return }
    PullToRefreshBox(isRefreshing = state.busy, onRefresh = { vm.dashboard() }) {
        Page {
            Intro("Tu espacio institucional", if (state.screen == Destination.STATS) "Actividad en cifras" else "Todo en orden.", profile?.institutionalScope.orEmpty(), DocsIcons.Home)
            if (state.screen == Destination.HOME) Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                OutlinedButton(onClick = { vm.navigate(Destination.DOCUMENTS) }, enabled = !state.busy, modifier = Modifier.weight(1f).heightIn(min = 56.dp)) { Icon(DocsIcons.Document, null); Spacer(Modifier.width(8.dp)); Text("Documentos") }
                OutlinedButton(onClick = { vm.navigate(Destination.SCAN) }, enabled = !state.busy, modifier = Modifier.weight(1f).heightIn(min = 56.dp)) { Icon(DocsIcons.Scan, null); Spacer(Modifier.width(8.dp)); Text("Validar QR") }
            }
            Field("Año (opcional)", year, !state.busy) { year = it }
            Action("Actualizar resumen", !state.busy) { vm.dashboard(if (year.isBlank()) emptyMap() else mapOf("anio" to year)) }
            state.dashboard?.let { data ->
                Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                    Metric("Generados", data.generados, Modifier.weight(1f), false)
                    Metric("Vigentes", data.vigentes, Modifier.weight(1f), true)
                }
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
        Intro("Archivo institucional", "Encuentra tu documento", "Busca por nombre o folio. Puedes afinar los resultados con más filtros.")
        Field("Nombre", filters["nombre"].orEmpty(), !state.busy) { filters = filters + ("nombre" to it) }
        Field("Folio", filters["folio"].orEmpty(), !state.busy) { filters = filters + ("folio" to it) }
        TextButton(onClick = { expanded = !expanded }) { Text(if (expanded) "Ocultar filtros" else "Más filtros") }
        if (expanded) listOf("curso" to "Curso", "evento" to "Evento", "anio" to "Año", "firmante" to "Firmante", "lote" to "Lote (UUID)", "fecha" to "Fecha (AAAA-MM-DD)", "tipo" to "Tipo", "institucion" to "Institución", "estado" to "Estado: Vigente / Vencido / Cancelado / Revocado").forEach { (key, label) ->
            Field(label, filters[key].orEmpty(), !state.busy) { filters = filters + (key to it) }
        }
        Action("Buscar", !state.busy) { vm.search(filters) }
        TextButton(enabled = !state.busy, onClick = { filters = emptyMap(); vm.search(emptyMap()) }) { Text("Limpiar filtros") }
        if (state.search == null && !state.busy) Empty("Busca un documento para ver los resultados de tu institución.")
        state.search?.let { data ->
            Text("${data.total} resultados · página ${data.pagina} · 25 por página")
            if (data.elementos.isEmpty()) Empty()
            data.elementos.forEach { row -> Panel(row.folio) {
                Text(row.nombre.orEmpty()); Text("${row.tipo} · ${row.institucion}"); StatusBadge(row.estado); Text(row.fechaUtc.take(10), style = MaterialTheme.typography.bodySmall)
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
        Intro("Documento oficial", doc.folio, doc.propietario)
        StatusBadge(doc.estado)
        Panel("Información documental") {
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
        Intro("Confianza verificable", "Valida un documento", "Escanea el QR o escribe su código para consultar el estado oficial.", DocsIcons.Scan)
        if (BuildConfig.TECHNICAL_SETTINGS) LocalNetworkPermission()
        Panel("Consulta pública") {
            Text("El QR solo identifica el documento. La API confirma su estado; no se abren enlaces externos.")
            Action(if (camera) "Cerrar cámara" else "Escanear QR", !state.busy) { camera = !camera }
            if (camera) QrCamera(onResult = { camera = false; value = it; kind = "qr"; vm.validate(it, "qr") })
            FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                listOf("codigo" to "Código", "qr" to "URL QR").plus(if (profile?.read == true) listOf("folio" to "Folio") else emptyList()).forEach { (key, label) ->
                    FilterChip(selected = kind == key, onClick = { kind = key }, label = { Text(label) })
                }
            }
            Field(when (kind) { "qr" -> "URL completa del QR"; "folio" -> "Folio (consulta autorizada)"; else -> "Código de validación" }, value, !state.busy) { value = it }
            Action("Consultar", !state.busy && value.isNotBlank()) { vm.validate(value, kind) }
            if (profile == null) Text("Sin sesión se admiten código y QR seguro. El folio no se ofrece como búsqueda pública enumerable.")
        }
        state.validation?.let { result -> Panel(if (result.esValido) "Documento válido" else "Documento no válido") {
            Icon(if (result.esValido) DocsIcons.Check else DocsIcons.Document, null, modifier = Modifier.size(40.dp), tint = if (result.esValido) MaterialTheme.colorScheme.secondary else MaterialTheme.colorScheme.error)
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
        Intro("Nueva emisión", "De plantilla a documento", "Selecciona una plantilla, completa los datos y revisa antes de confirmar.", DocsIcons.Add)
        StatusBadge(if (state.preparation != null) "3 · Confirmar emisión" else if (state.publication != null) "2 · Completar datos" else "1 · Elegir plantilla")
        Text("Emisión oficial desde plantilla publicada. Android no calcula folio, QR, firma ni PDF.")
        state.publications.forEach { pub ->
            Card(onClick = { vm.selectPublication(pub) }, enabled = !state.busy, modifier = Modifier.fillMaxWidth(),
                colors = CardDefaults.cardColors(containerColor = if (state.publication?.id == pub.id) MaterialTheme.colorScheme.primaryContainer else MaterialTheme.colorScheme.surfaceContainerLow)) {
                Row(Modifier.padding(20.dp), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(16.dp)) {
                    Icon(DocsIcons.Document, null)
                    Column(Modifier.weight(1f)) { Text(pub.plantilla, style = MaterialTheme.typography.titleMedium); Text("${pub.tipoDocumento} · v${pub.version}", style = MaterialTheme.typography.bodySmall) }
                    RadioButton(selected = state.publication?.id == pub.id, onClick = null)
                }
            }
        }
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
        Intro("Procesos de emisión", "Lotes", "Sigue el progreso y consulta cada documento generado por el servidor.", DocsIcons.Layers)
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
            Intro("Tu cuenta", "Perfil institucional", "Gestiona tu acceso y la seguridad de tu sesión.", DocsIcons.Person)
            Panel("Cuenta") {
                Surface(shape = CircleShape, color = MaterialTheme.colorScheme.primaryContainer, modifier = Modifier.size(56.dp)) {
                    Box(contentAlignment = Alignment.Center) { Text(profile.email.take(1).uppercase(), style = MaterialTheme.typography.headlineSmall) }
                }
                Text(profile.email, style = MaterialTheme.typography.titleMedium)
                FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) { profile.roles.forEach { StatusBadge(it) } }
                Text(profile.institutionalScope)
                TextButton(onClick = { vm.navigate(Destination.SETTINGS) }) { Icon(DocsIcons.Settings, null); Spacer(Modifier.width(8.dp)); Text("Ajustes de la aplicación") }
            }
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

@Composable private fun Metric(label: String, total: Int, modifier: Modifier, accent: Boolean) {
    Surface(modifier = modifier, shape = MaterialTheme.shapes.medium, color = if (accent) MaterialTheme.colorScheme.secondaryContainer else MaterialTheme.colorScheme.primaryContainer) {
        Column(Modifier.padding(20.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
            Icon(if (accent) DocsIcons.Check else DocsIcons.Document, null, modifier = Modifier.size(22.dp))
            Text(total.toString(), style = MaterialTheme.typography.headlineLarge)
            Text(label, style = MaterialTheme.typography.labelLarge)
        }
    }
}
