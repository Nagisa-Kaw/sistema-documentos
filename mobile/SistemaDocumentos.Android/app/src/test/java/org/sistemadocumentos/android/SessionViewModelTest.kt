package org.sistemadocumentos.android

import android.content.Intent
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.test.*
import kotlinx.coroutines.withContext
import okhttp3.OkHttpClient
import okhttp3.mockwebserver.MockResponse
import okhttp3.mockwebserver.MockWebServer
import okhttp3.tls.HandshakeCertificates
import okhttp3.tls.HeldCertificate
import org.junit.*
import org.junit.Assert.*
import org.junit.rules.TemporaryFolder
import org.sistemadocumentos.android.data.dto.*
import org.sistemadocumentos.android.data.repository.DocumentsRepository
import org.sistemadocumentos.android.data.security.*
import org.sistemadocumentos.android.di.MobileContainer
import org.sistemadocumentos.android.navigation.Destination
import org.sistemadocumentos.android.ui.DocumentsViewModel
import org.sistemadocumentos.android.util.PdfAccess
import org.sistemadocumentos.android.util.SessionPdfCache
import java.io.File
import java.net.InetAddress
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicInteger

@OptIn(ExperimentalCoroutinesApi::class)
class SessionViewModelTest {
    companion object { private val ports = AtomicInteger(24200) }
    @get:Rule val temporary = TemporaryFolder()
    private val dispatcher = StandardTestDispatcher()
    private val server = MockWebServer()
    private lateinit var repo: DocumentsRepository
    private lateinit var vm: DocumentsViewModel
    private lateinit var cache: SessionPdfCache
    private val store = object : SessionStore {
        var session: Session? = null
        override fun read() = session
        override fun write(session: Session) { this.session = session }
        override fun clear() { session = null }
    }
    private fun json(body: String, status: Int = 200) = MockResponse().setResponseCode(status).setHeader("Content-Type", "application/json").setBody(body)
    private val tokens = """{"accessToken":"synthetic-access","refreshToken":"synthetic-refresh","expiresIn":900}"""
    private val profile = """{"email":"unit@example.invalid","roles":["Emisor"],"debeCambiarPassword":false}"""
    private val document = """{"id":8,"folio":"UNIT-8","tipoDocumento":"Constancia","plantilla":"Unit","versionPlantilla":1,"propietario":"Unit","emitidoEn":"2026-10-15","estado":"Vigente","codigoValidacion":"abc123","datos":[]}"""
    private val page = """{"elementos":[],"total":0,"pagina":1,"tamano":25}"""

    @Before fun setup() {
        Dispatchers.setMain(dispatcher)
        val certificate = HeldCertificate.Builder().commonName("localhost").addSubjectAlternativeName("localhost").addSubjectAlternativeName("127.0.0.1").build()
        val tls = HandshakeCertificates.Builder().heldCertificate(certificate).build()
        val trusted = HandshakeCertificates.Builder().addTrustedCertificate(certificate.certificate).build()
        server.useHttps(tls.sslSocketFactory(), false); server.start(InetAddress.getByName("127.0.0.1"), ports.incrementAndGet())
        val client = OkHttpClient.Builder().sslSocketFactory(trusted.sslSocketFactory(), trusted.trustManager).retryOnConnectionFailure(false).build()
        repo = DocumentsRepository(store, client); repo.configure(server.url("/").toString())
        cache = SessionPdfCache(temporary.root)
        repo.boundary.subscribe { cache.clear(it.previous.scope) }
        val pdf = object : PdfAccess {
            override suspend fun download(id: Long) = cache.create(repo.boundary.snapshot().scope).apply { writeText("%PDF-unit") }
            override fun share(file: File): Intent = error("No Android chooser in JVM tests")
            override fun cleanup() { cache.cleanupExcept(repo.boundary.snapshot().scope) }
        }
        vm = DocumentsViewModel(object : MobileContainer {
            override val repository = repo
            override val pdf = pdf
            override val apiUrl = "" // No automatic restore/network in the test constructor.
            override fun configure(url: String) { repo.configure(url) }
        })
    }
    @After fun cleanup() { server.shutdown(); Dispatchers.resetMain() }
    private suspend fun ready() { vm.state.first { it.ready && !it.busy } }
    private suspend fun login() {
        server.enqueue(json(tokens)); server.enqueue(json(profile))
        repo.login("unit@example.invalid", "synthetic-only")
        server.takeRequest(); server.takeRequest()
    }
    private suspend fun detail() {
        server.enqueue(json(document)); server.enqueue(json("[]")); server.enqueue(json(page))
        vm.openDocument(8); ready()
        repeat(3) { server.takeRequest() }
        assertEquals(8, vm.state.value.document!!.id.toInt())
    }

    @Test fun definitive401RemovesDocumentFiltersSignerAndPrivatePdfButKeepsShareCopy() = runTest(dispatcher) {
        ready(); login(); detail()
        vm.downloadPdf(); ready()
        val privatePdf = vm.state.value.pdf!!
        val shared = cache.sharedCopy(repo.boundary.snapshot().scope, privatePdf)
        vm.selectPublication(Publication(1, "Unit", 1, "Constancia", emptyList()))
        vm.openSigner(Signer(1, "Unit signer", "Unit", "Unit", true, true, emptyList()))
        server.enqueue(json("{}", 401)); server.enqueue(json("{}", 401))
        vm.search(mapOf("nombre" to "private-name")); ready()
        val state = vm.state.value
        assertEquals(Destination.HOME, state.screen); assertNull(state.document); assertNull(state.pdf); assertNull(state.search)
        assertNull(state.signer); assertNull(state.publication); assertTrue(state.filters.isEmpty()); assertTrue(state.values.isEmpty())
        assertNull(state.dashboard); assertTrue(state.signatures.isEmpty()); assertTrue(state.lots.isEmpty())
        assertNull(repo.profile.value); assertNull(store.read()); assertFalse(privatePdf.exists()); assertEquals("%PDF-unit", shared.readText())
    }
    @Test fun forbiddenAnd503PreserveCurrentPrivateStateAndSession() = runTest(dispatcher) {
        ready(); login(); detail(); vm.downloadPdf(); ready()
        val privatePdf = vm.state.value.pdf!!; val stamp = repo.boundary.snapshot()
        for (status in listOf(403, 503)) {
            server.enqueue(json("{}", status)); vm.search(emptyMap()); ready()
            assertNotNull(vm.state.value.document); assertTrue(privatePdf.exists()); assertNotNull(repo.profile.value)
            assertEquals(stamp, repo.boundary.snapshot()); assertNotNull(vm.state.value.message)
        }
    }
    @Test fun logoutHasSameCompleteResetAndDoesNotClearUnresolvedEmissionLatch() = runTest(dispatcher) {
        ready(); login(); detail(); vm.downloadPdf(); ready()
        val privatePdf = vm.state.value.pdf!!; val ticket = repo.emissionSafety.begin(); repo.emissionSafety.uncertain(ticket)
        server.enqueue(MockResponse().setResponseCode(204)); vm.logout(); ready()
        assertNull(vm.state.value.document); assertNull(vm.state.value.pdf); assertFalse(privatePdf.exists()); assertNull(store.read())
        assertEquals(EmissionStatus.UNRESOLVED, repo.emissionSafety.status.value)
    }
    @Test fun delayedPrivateResponseCannotRestoreScreenAfterSessionWasCleared() = runTest(dispatcher) {
        ready(); login()
        server.enqueue(json(document).setBodyDelay(200, TimeUnit.MILLISECONDS))
        vm.openDocument(8); runCurrent()
        withContext(Dispatchers.IO) { assertNotNull(server.takeRequest(5, TimeUnit.SECONDS)) }
        repo.clearSession(); ready()
        assertNull(vm.state.value.document); assertEquals(Destination.HOME, vm.state.value.screen)
        assertEquals(3, server.requestCount) // No signature/metadata requests from the stale result.
    }
    @Test fun failedLoginStillShowsAnErrorAfterCentralInvalidation() = runTest(dispatcher) {
        ready(); server.enqueue(json("{}", 401))
        vm.login("unit@example.invalid", "synthetic-only"); ready()
        assertTrue(vm.state.value.message!!.contains("Credenciales")); assertNull(repo.profile.value)
    }
    @Test fun invalidSearchDateIsRejectedWithoutARequestAndKeepsLastDocument() = runTest(dispatcher) {
        ready(); login(); detail(); val requests = server.requestCount
        vm.search(mapOf("fecha" to "2026-02-29")); ready()
        assertEquals(requests, server.requestCount); assertNotNull(vm.state.value.document)
        assertTrue(vm.state.value.message!!.contains("Fecha"))
    }
    @Test fun auxiliaryMetadataOutageKeepsAuthorizedDetailAndPdfAvailable() = runTest(dispatcher) {
        ready(); login()
        server.enqueue(json(document)); server.enqueue(json("{}", 503))
        vm.openDocument(8); ready()
        assertEquals(Destination.DETAIL, vm.state.value.screen)
        assertEquals(8L, vm.state.value.document!!.id)
        assertNotNull(vm.state.value.message)
        vm.downloadPdf(); ready()
        assertEquals(Destination.PDF, vm.state.value.screen)
        assertTrue(vm.state.value.pdf!!.exists())
    }
}
