package org.sistemadocumentos.android.data.repository

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import okhttp3.OkHttpClient
import org.sistemadocumentos.android.data.api.DocumentsApi
import org.sistemadocumentos.android.data.dto.*
import org.sistemadocumentos.android.data.security.*
import org.sistemadocumentos.android.util.InputSafety
import retrofit2.Response
import retrofit2.Retrofit
import retrofit2.converter.gson.GsonConverterFactory
import java.util.concurrent.TimeUnit

class ApiFailure(val status: Int, message: String) : Exception(message)

class DocumentsRepository(private val store: SessionStore, private val client: OkHttpClient = defaultClient(),
    val boundary: SessionBoundary = SessionBoundary(),
    val emissionSafety: EmissionSafety = EmissionSafety(MemoryEmissionLockStore())) {
    companion object {
        fun defaultClient(): OkHttpClient = OkHttpClient.Builder().followRedirects(false).followSslRedirects(false)
            .retryOnConnectionFailure(false).connectTimeout(20, TimeUnit.SECONDS).readTimeout(120, TimeUnit.SECONDS)
            .callTimeout(150, TimeUnit.SECONDS)
            .addInterceptor { chain -> chain.proceed(chain.request().newBuilder().header("X-SistemaDocs-Request", "1").build()) }.build()
    }
    private val sessionMutex = Mutex()
    private val reconciliationMutex = Mutex()
    @Volatile private var service: DocumentsApi? = null
    @Volatile private var session: Session? = null
    @Volatile private var origin = ""
    private val _profile = MutableStateFlow<Profile?>(null)
    val profile = _profile.asStateFlow()
    fun configure(url: String) {
        val configured = InputSafety.apiOrigin(url)
        boundary.current(boundary.snapshot()) {
            if (origin.isNotEmpty() && configured != origin) clearSession(SessionEnd.SERVER_CHANGED)
            origin = configured
            service = Retrofit.Builder().baseUrl(origin).client(client).addConverterFactory(GsonConverterFactory.create()).build().create(DocumentsApi::class.java)
        }
    }
    private fun api() = requireNotNull(service) { "Configura primero el servidor HTTPS." }
    fun clearSession(reason: SessionEnd = SessionEnd.CLEARED) = boundary.invalidate(reason) {
        session = null; _profile.value = null; store.clear()
    }
    private fun save(tokens: TokenResponse, stamp: SessionStamp) = boundary.current(stamp) {
        require(tokens.accessToken.isNotBlank() && tokens.refreshToken.isNotBlank() && tokens.expiresIn in 1..86400) { "Respuesta de sesión inválida." }
        val value = Session(origin, tokens.accessToken, tokens.refreshToken, System.currentTimeMillis() + tokens.expiresIn * 1000)
        store.write(value); session = value
    }
    /** Public readiness only; no credential, emission or mutating request is automatically replayed. */
    suspend fun health() {
        val stamp = boundary.snapshot()
        val service = boundary.current(stamp) { api() }
        for (attempt in 0..2) {
            try {
                val response = try { kotlinx.coroutines.withTimeout(6_000) { service.health() } }
                    catch (_: kotlinx.coroutines.TimeoutCancellationException) { throw java.io.IOException("Readiness timeout") }
                val result = response.body()?.use { body ->
                    if (body.contentType()?.subtype != "json" || body.contentLength() > 4096) false
                    else runCatching { com.google.gson.JsonParser.parseString(body.string()).asJsonObject["status"].asString == "Healthy" }.getOrDefault(false)
                } ?: false
                response.errorBody()?.close()
                boundary.current(stamp) { Unit }
                if (response.isSuccessful && result) return
                if (response.isSuccessful) throw ApiFailure(502, "El servicio institucional no respondió como se esperaba. Contacta con soporte.")
                if (response.code() !in listOf(502, 503, 504) || attempt == 2) throw ApiFailure(response.code(), "El servicio institucional está temporalmente indisponible. Inténtalo más tarde.")
            } catch (e: javax.net.ssl.SSLException) { throw e }
            catch (e: java.io.IOException) { if (attempt == 2) throw e }
            delay((attempt + 1) * 600L)
        }
    }
    suspend fun login(email: String, password: String) {
        require(email.isNotBlank() && password.isNotBlank()) { "Completa correo y contraseña." }
        clearSession(SessionEnd.REPLACED)
        val stamp = boundary.snapshot()
        val service = boundary.current(stamp) { api() }
        save(body(service.login(LoginRequest(email.trim(), password))), stamp)
        try {
            val profile = body(service.me("Bearer " + boundary.current(stamp) { requireNotNull(session).access }))
            boundary.current(stamp) { _profile.value = profile }
        } catch (e: Exception) {
            boundary.publish(stamp) { clearSession(SessionEnd.UNAUTHORIZED) }
            throw e
        }
    }
    suspend fun restore(): Boolean {
        val stamp = boundary.snapshot()
        val saved = boundary.current(stamp) { store.read() } ?: return false
        if (saved.origin != origin) { boundary.current(stamp) { clearSession() }; return false }
        boundary.current(stamp) { session = saved }
        val profile = apiRequest { me(it) }
        boundary.current(stamp) { _profile.value = profile }
        return true
    }
    private suspend fun refresh(access: String, stamp: SessionStamp) = sessionMutex.withLock {
        val (current, service) = boundary.current(stamp) {
            (session ?: throw ApiFailure(401, "Inicia sesión nuevamente.")) to api()
        }
        if (current.access != access) return@withLock
        val response = service.refresh(RefreshRequest(current.refresh))
        boundary.current(stamp) { Unit }
        if (response.code() == 401) { response.errorBody()?.close(); boundary.current(stamp) { clearSession(SessionEnd.UNAUTHORIZED) }; throw ApiFailure(401, "Sesión vencida o revocada. Inicia sesión nuevamente.") }
        save(body(response), stamp)
    }
    private suspend fun <T> apiRequest(block: suspend DocumentsApi.(String) -> Response<T>): T {
        val stamp = boundary.snapshot()
        val service = boundary.current(stamp) { api() }
        return authorized(stamp) { service.block(it) }
    }
    suspend fun <T> authorized(block: suspend (String) -> Response<T>): T = authorized(boundary.snapshot(), block)
    private suspend fun <T> authorized(stamp: SessionStamp, block: suspend (String) -> Response<T>): T {
        val current = boundary.current(stamp) { session ?: throw ApiFailure(401, "Inicia sesión.") }
        if (current.expiresAt <= System.currentTimeMillis()) refresh(current.access, stamp)
        val access = boundary.current(stamp) { requireNotNull(session).access }
        var response = block("Bearer $access")
        if (!boundary.isCurrent(stamp)) { (response.body() as? java.io.Closeable)?.close(); response.errorBody()?.close(); throw SessionChanged() }
        if (response.code() == 401) { response.errorBody()?.close(); refresh(access, stamp); response = block("Bearer " + boundary.current(stamp) { requireNotNull(session).access }) }
        if (!boundary.isCurrent(stamp)) { (response.body() as? java.io.Closeable)?.close(); response.errorBody()?.close(); throw SessionChanged() }
        if (response.code() == 401) boundary.current(stamp) { clearSession(SessionEnd.UNAUTHORIZED) }
        return body(response)
    }
    private fun <T> body(response: Response<T>): T {
        if (!response.isSuccessful) {
            response.errorBody()?.close()
            throw ApiFailure(response.code(), when (response.code()) {
            400 -> "Datos inválidos. Revisa los campos y la configuración."
            401 -> "Credenciales incorrectas o sesión no vigente."
            403 -> "Tu cuenta no tiene permiso para esta operación."
            404 -> "Recurso no encontrado o no disponible para tu cuenta."
            409 -> "La operación cambió de estado. Actualiza antes de reintentar."
            429 -> "Demasiadas solicitudes. Espera antes de reintentar."
            else -> "El servidor no completó la operación. Intenta consultar nuevamente."
            })
        }
        return response.body() ?: throw ApiFailure(502, "Respuesta del servidor incompleta.")
    }
    suspend fun logout(): Boolean {
        val stamp = boundary.snapshot()
        return try {
            val current = session
            if (current != null) {
                val service = boundary.current(stamp) { api() }
                if (current.expiresAt <= System.currentTimeMillis()) refresh(current.access, stamp)
                val access = boundary.current(stamp) { requireNotNull(session).access }
                var response = service.logout("Bearer $access")
                boundary.current(stamp) { Unit }
                if (response.code() == 401) {
                    response.errorBody()?.close()
                    refresh(access, stamp)
                    response = service.logout("Bearer " + boundary.current(stamp) { requireNotNull(session).access })
                    boundary.current(stamp) { Unit }
                }
                response.errorBody()?.close()
                if (!response.isSuccessful) throw ApiFailure(response.code(), "No se pudo revocar la sesión remota.")
            }
            true
        } catch (_: Exception) { false } finally { boundary.publish(stamp) { clearSession(SessionEnd.LOGOUT) } }
    }
    suspend fun changePassword(request: PasswordRequest) {
        require(request.nueva == request.confirmacion) { "La confirmación no coincide." }
        val stamp = boundary.snapshot()
        val service = boundary.current(stamp) { api() }
        val current = session ?: throw ApiFailure(401, "Inicia sesión.")
        if (current.expiresAt <= System.currentTimeMillis()) refresh(current.access, stamp)
        val access = boundary.current(stamp) { requireNotNull(session).access }
        var response = service.password("Bearer $access", request)
        boundary.current(stamp) { Unit }
        if (response.code() == 401) { response.errorBody()?.close(); refresh(access, stamp); response = service.password("Bearer " + boundary.current(stamp) { requireNotNull(session).access }, request) }
        boundary.current(stamp) { Unit }
        response.errorBody()?.close()
        if (response.code() == 401) boundary.current(stamp) { clearSession(SessionEnd.UNAUTHORIZED) }
        if (!response.isSuccessful) throw ApiFailure(response.code(), "No se pudo cambiar la contraseña. Revisa las reglas y la contraseña actual.")
        boundary.current(stamp) { clearSession(SessionEnd.PASSWORD_CHANGED) }
    }
    suspend fun dashboard(filters: Map<String, String> = emptyMap()) = apiRequest { dashboard(it, filters) }
    suspend fun search(filters: Map<String, String>, page: Int) = apiRequest { search(it, filters.filterValues { v -> v.isNotBlank() } + mapOf("pagina" to page.toString(), "tamano" to "25")) }
    suspend fun document(id: Long) = apiRequest { document(it, id) }
    suspend fun signatures(id: Long) = apiRequest { signatures(it, id) }
    suspend fun pdf(id: Long) = apiRequest { pdf(it, id) }
    suspend fun validationCode(code: String): Validation {
        val stamp = boundary.snapshot()
        val service = boundary.current(stamp) { api() }
        return body(service.validateCode(InputSafety.code(code)))
    }
    suspend fun validationQr(qr: String): Validation {
        val stamp = boundary.snapshot()
        val (service, configuredOrigin) = boundary.current(stamp) { api() to origin }
        return body(service.validateQr(InputSafety.qrToken(qr, configuredOrigin)))
    }
    suspend fun documentValidation(id: Long): Validation {
        // Read the authorized canonical code, then consult public validation; never navigate a redirect.
        val stamp = boundary.snapshot()
        val service = boundary.current(stamp) { api() }
        val code = document(id).codigoValidacion
        boundary.current(stamp) { Unit }
        return body(service.validateCode(InputSafety.code(code)))
    }
    suspend fun validationFolio(folio: String): Validation {
        require(profile.value?.read == true) { "Por folio se requiere una sesión autorizada. Sin sesión utiliza código o QR seguro." }
        val result = search(mapOf("folio" to folio.trim(), "folioExacto" to "true"), 1)
        return documentValidation(result.elementos.firstOrNull()?.id ?: throw ApiFailure(404, "Documento no encontrado."))
    }
    suspend fun publications() = apiRequest { publications(it) }
    suspend fun prepare(request: PrepareRequest): Preparation {
        emissionSafety.requireAvailable()
        return apiRequest { prepare(it, request) }
    }
    suspend fun confirm(request: ConfirmRequest): Document {
        require(profile.value?.issue == true) { "Inicia sesión con una cuenta autorizada para emitir." }
        val stamp = boundary.snapshot()
        val ticket = boundary.current(stamp) {
            emissionSafety.begin(PendingEmission(request.preparacionId, origin, pendingOwner()))
        }
        try {
            val document = apiRequest { confirm(it, request) }
            require(document.id > 0 && !document.folio.isNullOrBlank()) { "El servidor no confirmó la identidad del documento." }
            boundary.current(stamp) { emissionSafety.confirmed(ticket) }
            return document
        } catch (e: Throwable) {
            // Includes timeouts and cancellation: none is proof that the API rolled back.
            emissionSafety.uncertain(ticket)
            throw e
        }
    }
    private fun pendingOwner(): String {
        val account = profile.value ?: throw ApiFailure(401, "Inicia sesión para consultar la emisión pendiente.")
        return account.id?.takeIf { it.isNotBlank() }?.let { "id:$it" }
            ?: "email:" + account.email.trim().lowercase(java.util.Locale.ROOT)
    }
    suspend fun recoverPending(): Document? = reconciliationMutex.withLock {
        val stamp = boundary.snapshot()
        val pending = boundary.current(stamp) { emissionSafety.pendingFor(origin, pendingOwner()) }
        // Retries across process restarts are bounded by the encrypted attempts counter.
        // A request always carries the original preparation ID; no call to prepare is made.
        for (wait in listOf(0L, 1000L, 3000L)) {
            if (wait > 0) delay(wait)
            try {
                val state = apiRequest { reconcile(it, pending.preparationId) }
                require(state.preparacionId == pending.preparationId) { "La respuesta no corresponde a la operación pendiente." }
                when (state.estado) {
                    "Confirmada" -> {
                        val id = requireNotNull(state.documentoId).also { require(it > 0) }
                        val document = apiRequest { document(it, id) }
                        require(document.id == id && document.folio.isNotBlank())
                        boundary.current(stamp) { emissionSafety.reconciled(pending) }
                        return@withLock document
                    }
                    "ExpiradaSinEmision" -> {
                        require(state.sinEmisionDefinitiva && state.documentoId == null)
                        boundary.current(stamp) { emissionSafety.reconciled(pending) }
                        return@withLock null
                    }
                    "Preparada" -> {
                        require(state.puedeReintentarMismaPreparacion && !state.sinEmisionDefinitiva && state.documentoId == null)
                        val current = boundary.current(stamp) { emissionSafety.pendingFor(origin, pendingOwner()) }
                        if (current.attempts >= 3) continue
                        val ticket = boundary.current(stamp) { emissionSafety.retry(current) }
                        try {
                            val document = apiRequest { confirm(it, ConfirmRequest(pending.preparationId)) }
                            require(document.id > 0 && document.folio.isNotBlank())
                            boundary.current(stamp) { emissionSafety.confirmed(ticket) }
                            return@withLock document
                        } catch (e: Throwable) { emissionSafety.uncertain(ticket); throw e }
                    }
                    "EnProceso" -> Unit
                    else -> throw EmissionUnresolved()
                }
            } catch (e: CancellationException) { throw e }
            catch (e: SessionChanged) { throw e }
            catch (e: ApiFailure) { if (e.status in listOf(400, 401, 403, 404)) throw e }
            catch (_: Exception) { /* Keep the durable identity and bounded unresolved state. */ }
        }
        throw EmissionUnresolved()
    }
    suspend fun lots() = apiRequest { lots(it) }
    suspend fun lot(id: String, page: Int = 1) = apiRequest { lot(it, id, page) }
    suspend fun lotAction(id: String, action: String): Lot {
        require(action in setOf("pausar", "reanudar", "cancelar", "reintentar"))
        return apiRequest { lotAction(it, id, action) }
    }
    suspend fun signers() = apiRequest { signers(it) }
    suspend fun signerState(id: Long, active: Boolean) = apiRequest { signerState(it, id, SignerState(active)) }
    suspend fun signatureImage(id: Long, seal: Boolean) = apiRequest { signatureImage(it, id, seal) }
}
