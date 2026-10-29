package org.sistemadocumentos.android

import kotlinx.coroutines.runBlocking
import okhttp3.OkHttpClient
import okhttp3.mockwebserver.*
import okhttp3.tls.*
import org.junit.*
import org.junit.Assert.*
import org.sistemadocumentos.android.data.dto.Session
import org.sistemadocumentos.android.data.repository.*
import org.sistemadocumentos.android.data.security.SessionStore
import java.net.InetAddress
import java.util.concurrent.atomic.AtomicInteger
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.CoroutineStart
import kotlinx.coroutines.async
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.util.concurrent.TimeUnit
import org.sistemadocumentos.android.data.dto.*
import org.sistemadocumentos.android.data.security.*
import org.sistemadocumentos.android.ui.SearchFilters
import retrofit2.Response
import okhttp3.ResponseBody.Companion.toResponseBody

class RepositoryTest {
    companion object { private val nextPort = AtomicInteger(24000) }
    private val server = MockWebServer()
    private val cert = HeldCertificate.Builder().commonName("localhost").addSubjectAlternativeName("localhost").addSubjectAlternativeName("127.0.0.1").build()
    private val tls = HandshakeCertificates.Builder().heldCertificate(cert).build()
    private val trusted = HandshakeCertificates.Builder().addTrustedCertificate(cert.certificate).build()
    private val store = object : SessionStore {
        var value: Session? = null
        override fun read() = value
        override fun write(session: Session) { value = session }
        override fun clear() { value = null }
    }
    private lateinit var repo: DocumentsRepository
    @Before fun setUp() {
        server.useHttps(tls.sslSocketFactory(), false)
        // Explicit loopback test ports avoid Windows hypervisor-reserved ephemeral bind ranges.
        server.start(InetAddress.getByName("127.0.0.1"), nextPort.incrementAndGet())
        repo = DocumentsRepository(store, OkHttpClient.Builder().sslSocketFactory(trusted.sslSocketFactory(), trusted.trustManager).followRedirects(false).build())
        repo.configure(server.url("/").toString())
    }
    @After fun close() { server.shutdown() }
    private fun json(value: String, code: Int = 200) = MockResponse().setResponseCode(code).setHeader("Content-Type", "application/json").setBody(value)
    private val tokens = """{"accessToken":"synthetic-access","refreshToken":"synthetic-refresh","expiresIn":900}"""
    private val profile = """{"email":"qa@example","roles":["Emisor"],"debeCambiarPassword":false}"""
    private suspend fun login() { server.enqueue(json(tokens)); server.enqueue(json(profile)); repo.login("qa@example", "synthetic-test-only"); server.takeRequest(); server.takeRequest() }
    @Test fun loginAndEncryptedStoreContract() = runBlocking { login(); assertTrue(repo.profile.value!!.issue); assertEquals("synthetic-access", store.read()!!.access) }
    @Test fun unauthorizedRefreshOnce() = runBlocking {
        login(); server.enqueue(json("{}", 401)); server.enqueue(json(tokens)); server.enqueue(json("[]"))
        assertTrue(repo.publications().isEmpty())
        assertEquals("/api/documentos/publicaciones", server.takeRequest().path)
        assertEquals("/api/mobile/auth/refresh", server.takeRequest().path)
        assertEquals("/api/documentos/publicaciones", server.takeRequest().path)
    }
    @Test fun forbiddenDoesNotRefresh() = runBlocking {
        login(); server.enqueue(json("{}", 403))
        try { repo.publications(); fail("Expected forbidden") } catch (e: ApiFailure) { assertEquals(403, e.status) }
        server.takeRequest(); assertEquals(3, server.requestCount)
    }
    @Test fun revokedRefreshClearsSession() = runBlocking {
        login(); server.enqueue(json("{}", 401)); server.enqueue(json("{}", 401))
        try { repo.publications(); fail("Expected revoked") } catch (e: ApiFailure) { assertEquals(401, e.status) }
        assertNull(repo.profile.value); assertNull(store.read())
    }
    @Test fun anonymousValidationNeverSendsBearer() = runBlocking {
        login(); server.enqueue(json("""{"esValido":false,"resultado":"NoEncontrado"}"""))
        assertFalse(repo.validationCode("ABC123XYZ").esValido); assertNull(server.takeRequest().getHeader("Authorization"))
    }
    @Test fun configureOtherHostClearsSession() = runBlocking { login(); repo.configure("https://other.example"); assertNull(store.read()); assertNull(repo.profile.value) }
    @Test fun restoreUsesSameServerOnly() = runBlocking { login(); val newRepo = DocumentsRepository(store); newRepo.configure("https://other.example"); assertFalse(newRepo.restore()); assertNull(store.read()) }
    @Test fun logoutCleansStorage() = runBlocking { login(); server.enqueue(MockResponse().setResponseCode(204)); assertTrue(repo.logout()); assertNull(store.read()); assertNull(repo.profile.value) }
    @Test fun logoutRefreshesBeforeReportingRemoteRevocation() = runBlocking {
        login(); server.enqueue(json("{}", 401)); server.enqueue(json(tokens)); server.enqueue(MockResponse().setResponseCode(204))
        assertTrue(repo.logout())
        assertEquals("/api/mobile/auth/logout", server.takeRequest().path)
        assertEquals("/api/mobile/auth/refresh", server.takeRequest().path)
        assertEquals("/api/mobile/auth/logout", server.takeRequest().path)
        assertNull(store.read())
    }
    @Test fun failedRemoteLogoutStillClearsLocalSessionAndReportsIt() = runBlocking {
        login(); server.enqueue(json("{}", 503)); assertFalse(repo.logout()); assertNull(store.read()); assertNull(repo.profile.value)
    }
    @Test fun officialRequestUsesOnlyPreparation() = runBlocking {
        login(); server.enqueue(json("""{"id":7,"folio":"QA-1","datos":[],"estado":"Vigente"}"""))
        repo.confirm(org.sistemadocumentos.android.data.dto.ConfirmRequest("synthetic-operation"))
        val body = server.takeRequest().body.readUtf8(); assertEquals("{\"preparacionId\":\"synthetic-operation\"}", body)
    }
    @Test fun definitive401InvalidatesOnceAfterRefreshAndCallsAllResourceListeners() = runBlocking {
        login()
        var filesCleared = 0; var screensCleared = 0
        repo.boundary.subscribe { filesCleared++ }
        repo.boundary.subscribe { screensCleared++ }
        server.enqueue(json("{}", 401)); server.enqueue(json(tokens)); server.enqueue(json("{}", 401))
        try { repo.publications(); fail("401 expected") } catch (e: ApiFailure) { assertEquals(401, e.status) }
        assertEquals(1, filesCleared); assertEquals(1, screensCleared)
        assertNull(store.read()); assertNull(repo.profile.value)
    }
    @Test fun forbiddenAndUnavailableDoNotInvalidateSessionOrFiles() = runBlocking {
        login(); val saved = store.read(); var invalidated = 0
        repo.boundary.subscribe { invalidated++ }
        for (code in listOf(403, 503)) {
            server.enqueue(json("{}", code))
            try { repo.publications(); fail("Failure expected") } catch (e: ApiFailure) { assertEquals(code, e.status) }
        }
        assertEquals(saved, store.read()); assertNotNull(repo.profile.value); assertEquals(0, invalidated)
    }
    @Test fun forbiddenRefreshDoesNotDestroyCredentials() = runBlocking {
        login(); val saved = store.read()
        server.enqueue(json("{}", 401)); server.enqueue(json("{}", 403))
        try { repo.publications(); fail("403 expected") } catch (e: ApiFailure) { assertEquals(403, e.status) }
        assertEquals(saved, store.read()); assertNotNull(repo.profile.value)
    }
    @Test fun restore503PreservesSavedSessionForLaterRecovery() = runBlocking {
        login(); val saved = store.read()
        val restored = DocumentsRepository(store, OkHttpClient.Builder().sslSocketFactory(trusted.sslSocketFactory(), trusted.trustManager).followRedirects(false).build())
        restored.configure(server.url("/").toString())
        server.enqueue(json("{}", 503))
        try { restored.restore(); fail("503 expected") } catch (e: ApiFailure) { assertEquals(503, e.status) }
        assertEquals(saved, store.read())
    }
    @Test fun lateResponseFromOldSessionCannotBeAccepted() = runBlocking {
        login(); val pending = CompletableDeferred<Response<String>>()
        val result = async(start = CoroutineStart.UNDISPATCHED) {
            try { repo.authorized { pending.await() }; false } catch (_: SessionChanged) { true }
        }
        repo.clearSession(); pending.complete(Response.success("old private response"))
        assertTrue(result.await()); assertNull(repo.profile.value)
    }
    @Test fun late401CannotClearANewerLogin() = runBlocking {
        login(); val pending = CompletableDeferred<Response<String>>()
        val result = async(start = CoroutineStart.UNDISPATCHED) {
            try { repo.authorized { pending.await() }; false } catch (_: SessionChanged) { true }
        }
        login()
        pending.complete(Response.error(401, "".toResponseBody()))
        assertTrue(result.await()); assertNotNull(store.read()); assertTrue(repo.profile.value!!.issue)
    }
    @Test fun searchSendsRealSignerLotAndDateContractAndPagination() = runBlocking {
        login(); server.enqueue(json("""{"elementos":[],"total":0,"pagina":2,"tamano":25}"""))
        val lot = "12345678-1234-1234-1234-123456789abc"
        repo.search(SearchFilters.normalize(mapOf("firmante" to "  Ana & Luis  ", "lote" to lot, "fecha" to "2026-10-15")), 2)
        val query = server.takeRequest().requestUrl!!
        assertEquals("Ana & Luis", query.queryParameter("firmante")); assertEquals(lot, query.queryParameter("lote"))
        assertEquals("2026-10-15", query.queryParameter("fecha")); assertEquals("2", query.queryParameter("pagina")); assertEquals("25", query.queryParameter("tamano"))
    }
    @Test fun constanciasComesFromResponseAndMissingValueStaysUnknown() = runBlocking {
        login(); server.enqueue(json("""{"generados":83,"constancias":17}""")); assertEquals(17, repo.dashboard().constancias)
        server.enqueue(json("""{"generados":83}""")); assertNull(repo.dashboard().constancias)
    }
    @Test fun changingServerDuringRefreshNeverSendsOldTokensToTheNewOrigin() = runBlocking {
        login()
        val other = MockWebServer(); other.useHttps(tls.sslSocketFactory(), false)
        other.start(InetAddress.getByName("127.0.0.1"), 24099)
        try {
            server.enqueue(json("{}", 401)); server.enqueue(json(tokens).setBodyDelay(250, TimeUnit.MILLISECONDS))
            val result = async { try { repo.publications(); false } catch (_: SessionChanged) { true } }
            withContext(Dispatchers.IO) { repeat(2) { assertNotNull(server.takeRequest(5, TimeUnit.SECONDS)) } }
            repo.configure(other.url("/").toString())
            assertTrue(result.await()); assertEquals(0, other.requestCount); assertNull(store.read())
        } finally { other.shutdown() }
    }
    @Test fun aLateLogoutCannotEraseTheNextLogin() = runBlocking {
        login(); server.enqueue(MockResponse().setResponseCode(204).setHeadersDelay(250, TimeUnit.MILLISECONDS))
        val logout = async { repo.logout() }
        withContext(Dispatchers.IO) { assertNotNull(server.takeRequest(5, TimeUnit.SECONDS)) }
        login()
        assertFalse(logout.await()); assertNotNull(repo.profile.value); assertNotNull(store.read())
    }
}
