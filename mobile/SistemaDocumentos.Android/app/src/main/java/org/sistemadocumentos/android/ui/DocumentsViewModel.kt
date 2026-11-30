package org.sistemadocumentos.android.ui

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import org.sistemadocumentos.android.data.dto.*
import org.sistemadocumentos.android.data.repository.ApiFailure
import org.sistemadocumentos.android.di.MobileContainer
import org.sistemadocumentos.android.data.security.*
import org.sistemadocumentos.android.navigation.Destination
import java.io.File
import javax.net.ssl.SSLException
import java.io.IOException

data class MobileState(
    val screen: Destination = Destination.HOME, val busy: Boolean = false, val message: String? = null,
    val dashboard: Dashboard? = null, val dashboardFilters: Map<String, String> = emptyMap(), val search: SearchPage? = null, val filters: Map<String, String> = emptyMap(),
    val document: Document? = null, val institution: String? = null, val signatures: List<SignatureHistory> = emptyList(), val signaturesLoaded: Boolean = false, val pdf: File? = null,
    val validation: Validation? = null, val publications: List<Publication> = emptyList(),
    val publication: Publication? = null, val values: Map<String, String> = emptyMap(), val preparation: Preparation? = null,
    val lots: List<Lot> = emptyList(), val lot: Lot? = null, val signers: List<Signer> = emptyList(),
    val signer: Signer? = null, val image: Bitmap? = null, val ready: Boolean = false, val connection: String? = null
)

class DocumentsViewModel(val container: MobileContainer) : ViewModel() {
    private val repo = container.repository
    val profile = repo.profile
    val emissionStatus = repo.emissionSafety.status
    private val _state = MutableStateFlow(MobileState())
    val state = _state.asStateFlow()
    private var polling: Job? = null
    private var active: Job? = null
    private val unsubscribe = repo.boundary.subscribe { event ->
        polling?.cancel()
        // Release screen references; immediate Bitmap.recycle can race Compose's RenderThread.
        _state.value = MobileState(ready = true, busy = _state.value.busy,
            message = if (event.reason == SessionEnd.UNAUTHORIZED) "La sesión dejó de ser válida. Inicia sesión nuevamente." else null)
    }

    /** Only the session that began an operation may publish its response into the UI. */
    private inner class Operation(var stamp: SessionStamp = repo.boundary.snapshot()) {
        fun acceptSessionChange() { stamp = repo.boundary.snapshot() }
        fun publish(transform: (MobileState) -> MobileState): Boolean = repo.boundary.publish(stamp) { _state.value = transform(_state.value) }
    }
    init { run {
        if (container.apiUrl.isNotBlank()) {
            repo.health()
            publish { it.copy(connection = "Servicio disponible. Conexión segura verificada.") }
        }
        if (container.apiUrl.isNotBlank() && repo.restore() && profile.value?.read == true && profile.value?.debeCambiarPassword != true) loadDashboard()
        recoverIfPending()
        publish { it.copy(ready = true) }
    } }
    private fun run(block: suspend Operation.() -> Unit) {
        if (_state.value.busy) return
        val operation = Operation()
        _state.value = _state.value.copy(busy = true, message = null)
        active = viewModelScope.launch {
            try { operation.block() }
            catch (e: CancellationException) { throw e }
            catch (e: Exception) { operation.publish { it.copy(message = userError(e)) } }
            finally { _state.value = _state.value.copy(busy = false, ready = true) }
        }
    }
    override fun onCleared() { unsubscribe(); polling?.cancel(); super.onCleared() }
    fun dismiss() { _state.value = _state.value.copy(message = null) }
    fun restoreSession() = run {
        if (repo.restore()) { if (profile.value?.read == true && profile.value?.debeCambiarPassword != true) loadDashboard() }
        else publish { it.copy(message = "No hay sesión guardada para este servidor.") }
        recoverIfPending()
    }
    fun checkConnection() = run {
        publish { it.copy(connection = null) }
        if (container.apiUrl.isBlank()) publish { it.copy(connection = "Servicio pendiente de activación institucional.") }
        else { repo.health(); publish { it.copy(connection = "Servicio disponible. Conexión segura verificada.") } }
    }
    fun configure(url: String) = run {
        val target = if (_state.value.screen == Destination.SETTINGS) Destination.SETTINGS else Destination.HOME
        container.configure(url); acceptSessionChange()
        publish { MobileState(screen = target, ready = true, busy = true, message = "Servidor HTTPS configurado.") }
    }
    fun login(email: String, password: String) = run {
        try { repo.login(email, password) }
        catch (e: Exception) { if (e !is SessionChanged && profile.value == null) acceptSessionChange(); throw e }
        acceptSessionChange()
        publish { MobileState(ready = true, busy = true) }
        if (profile.value?.read == true && profile.value?.debeCambiarPassword != true) loadDashboard()
        recoverIfPending()
    }
    fun logout() = run {
        val revoked = repo.logout(); acceptSessionChange()
        publish { MobileState(ready = true, busy = true, message = if (revoked) "Sesiones de esta cuenta revocadas." else "Sesión local eliminada. Sin conexión no se confirmó la revocación remota.") }
    }
    fun password(actual: String, nueva: String, confirmation: String) = run {
        repo.changePassword(PasswordRequest(actual, nueva, confirmation)); acceptSessionChange()
        publish { MobileState(ready = true, busy = true, message = "Contraseña actualizada. Inicia sesión nuevamente.") }
    }
    fun navigate(to: Destination) {
        if (_state.value.busy) return
        polling?.cancel()
        _state.value = _state.value.copy(screen = to, message = null)
        when (to) {
            Destination.HOME, Destination.STATS -> if (profile.value?.read == true) dashboard()
            Destination.DOCUMENTS -> search(_state.value.filters, 1)
            Destination.GENERATE -> run {
                repo.emissionSafety.requireAvailable()
                val publications = repo.publications(); publish { it.copy(publications = publications) }
            }
            Destination.LOTS -> run { val lots = repo.lots(); publish { it.copy(lots = lots) } }
            Destination.SIGNERS -> run { val signers = repo.signers(); publish { it.copy(signers = signers) } }
            else -> Unit
        }
    }
    fun back() { _state.value.screen.parent()?.let(::navigate) }
    private suspend fun Operation.loadDashboard(filters: Map<String, String> = emptyMap()) {
        val checked = SearchFilters.normalize(filters)
        val dashboard = repo.dashboard(checked); publish { it.copy(dashboard = dashboard, dashboardFilters = checked) }
    }
    fun dashboard(filters: Map<String, String>? = null) = run { loadDashboard(filters ?: _state.value.dashboardFilters) }
    fun search(filters: Map<String, String>, page: Int = 1) = run {
        require(page > 0)
        val checked = SearchFilters.normalize(filters)
        val result = repo.search(checked, page); publish { it.copy(search = result, filters = checked) }
    }
    fun openDocument(id: Long) = run {
        val document = repo.document(id)
        // A metadata outage must not hide a document that the server already authorized.
        if (!publish { it.copy(document = document, institution = null, signatures = emptyList(), signaturesLoaded = false, screen = Destination.DETAIL, pdf = null) }) return@run
        val signatures = repo.signatures(id)
        publish { it.copy(signatures = signatures, signaturesLoaded = true) }
        val institution = repo.search(mapOf("folio" to document.folio, "folioExacto" to "true"), 1).elementos.firstOrNull { it.id == id }?.institucion
        publish { it.copy(institution = institution, signatures = signatures) }
    }
    fun downloadPdf() = run {
        val file = container.pdf.download(requireNotNull(_state.value.document).id)
        if (!publish { it.copy(pdf = file, screen = Destination.PDF) }) file.delete()
    }
    fun validate(value: String, kind: String) = run {
        publish { it.copy(validation = null) }
        val result = when (kind) { "qr" -> repo.validationQr(value); "folio" -> repo.validationFolio(value); else -> repo.validationCode(value) }
        publish { it.copy(validation = result, screen = Destination.SCAN) }
    }
    fun validateDocument() = run {
        val result = repo.documentValidation(requireNotNull(_state.value.document).id)
        publish { it.copy(validation = result, screen = Destination.SCAN) }
    }
    fun selectPublication(value: Publication) {
        if (_state.value.busy || emissionStatus.value != EmissionStatus.AVAILABLE) return
        _state.value = _state.value.copy(publication = value, preparation = null, values = value.variables.filter { !it.automatica }.associate { it.clave to (it.valorPredeterminado ?: "") })
    }
    fun value(key: String, value: String) {
        if (_state.value.busy || emissionStatus.value != EmissionStatus.AVAILABLE) return
        _state.value = _state.value.copy(values = _state.value.values + (key to value), preparation = null)
    }
    fun prepare() = run {
        repo.emissionSafety.requireAvailable()
        val current = _state.value
        val pub = requireNotNull(current.publication)
        val values = GenerationValues.parse(pub.variables, current.values)
        val preparation = repo.prepare(PrepareRequest(pub.id, values)); publish { it.copy(preparation = preparation) }
    }
    fun issue() = run {
        val current = requireNotNull(_state.value.preparation) { "Revisa los datos antes de confirmar." }
        val document = repo.confirm(ConfirmRequest(current.preparacionId))
        // Confirmed emission survives failure of auxiliary metadata, but never session invalidation.
        if (!publish { it.copy(document = document, institution = null, signatures = emptyList(), signaturesLoaded = false, screen = Destination.DETAIL, preparation = null, pdf = null) }) return@run
        val signatures = repo.signatures(document.id)
        publish { it.copy(signatures = signatures, signaturesLoaded = true) }
        val institution = repo.search(mapOf("folio" to document.folio, "folioExacto" to "true"), 1).elementos.firstOrNull { it.id == document.id }?.institucion
        publish { it.copy(institution = institution, signatures = signatures) }
    }
    fun recoverEmission() = run { recoverIfPending() }
    private suspend fun Operation.recoverIfPending() {
        if (profile.value?.issue != true || profile.value?.debeCambiarPassword == true || emissionStatus.value != EmissionStatus.UNRESOLVED) return
        val document = repo.recoverPending()
        if (document != null) publish { it.copy(document = document, institution = null, signatures = emptyList(), signaturesLoaded = false,
            screen = Destination.DETAIL, preparation = null, pdf = null, message = "El servidor confirmó el documento de la operación pendiente.") }
        else publish { it.copy(preparation = null, message = "El servidor confirmó que la operación expiró sin emitir un documento.") }
    }
    fun openLot(id: String, page: Int = 1) = run {
        polling?.cancel()
        val lot = repo.lot(id, page)
        if (publish { it.copy(lot = lot, screen = Destination.LOT) }) pollLot()
    }
    private fun pollLot() {
        val operation = Operation()
        polling = viewModelScope.launch {
            while (repo.boundary.isCurrent(operation.stamp) && _state.value.screen == Destination.LOT && profile.value != null) {
                delay(4000)
                if (_state.value.busy) continue
                try {
                    val current = _state.value.lot ?: break
                    val lot = repo.lot(current.id, current.pagina.coerceAtLeast(1))
                    if (!operation.publish { if (it.screen == Destination.LOT) it.copy(lot = lot) else it }) break
                } catch (e: CancellationException) { throw e }
                catch (e: Exception) { operation.publish { it.copy(message = userError(e)) }; break }
            }
        }
    }
    fun lotAction(action: String) = run {
        polling?.cancel()
        val lot = repo.lotAction(requireNotNull(_state.value.lot).id, action)
        if (publish { it.copy(lot = lot) }) pollLot()
    }
    fun openSigner(value: Signer) { _state.value = _state.value.copy(signer = value, image = null, screen = Destination.SIGNER) }
    fun signerState() = run {
        val current = requireNotNull(_state.value.signer)
        val signer = repo.signerState(current.id, !current.activo)
        val signers = repo.signers(); publish { it.copy(signer = signer, signers = signers) }
    }
    fun signerImage(id: Long, seal: Boolean) = run {
        val bitmap = withContext(Dispatchers.IO) {
            repo.signatureImage(id, seal).use { body ->
                require(body.contentType()?.type == "image" && body.contentLength() in 1..(5 * 1024 * 1024)) { "Imagen no admitida." }
                val bytes = body.bytes()
                val bounds = BitmapFactory.Options().apply { inJustDecodeBounds = true }
                BitmapFactory.decodeByteArray(bytes, 0, bytes.size, bounds)
                require(bounds.outWidth in 1..8000 && bounds.outHeight in 1..8000) { "Dimensiones no admitidas." }
                val options = BitmapFactory.Options().apply { inSampleSize = (maxOf(bounds.outWidth, bounds.outHeight) / 1200).coerceAtLeast(1) }
                requireNotNull(BitmapFactory.decodeByteArray(bytes, 0, bytes.size, options))
            }
        }
        if (!publish { it.copy(image = bitmap) }) bitmap.recycle()
    }
    companion object {
        fun userError(e: Exception): String = when (e) {
            is EmissionUnresolved -> e.message.orEmpty()
            is SessionChanged -> e.message.orEmpty()
            is ApiFailure -> e.message ?: "Operación no disponible."
            is SSLException -> "No se pudo verificar la conexión segura con la institución. Inténtalo más tarde o avisa a soporte."
            is IOException -> "Sin conexión con la institución. Comprueba Internet y vuelve a intentarlo. Tus operaciones pendientes se conservan."
            is IllegalArgumentException -> e.message ?: "Datos no admitidos."
            else -> "No se pudo completar la operación. Actualiza o reintenta."
        }
    }
}
