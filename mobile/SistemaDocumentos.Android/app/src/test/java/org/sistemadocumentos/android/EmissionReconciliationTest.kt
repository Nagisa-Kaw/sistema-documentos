package org.sistemadocumentos.android

import kotlinx.coroutines.runBlocking
import okhttp3.OkHttpClient
import okhttp3.mockwebserver.MockResponse
import okhttp3.mockwebserver.MockWebServer
import okhttp3.tls.HandshakeCertificates
import okhttp3.tls.HeldCertificate
import org.junit.Assert.*
import org.junit.Test
import org.sistemadocumentos.android.data.dto.Session
import org.sistemadocumentos.android.data.repository.ApiFailure
import org.sistemadocumentos.android.data.repository.DocumentsRepository
import org.sistemadocumentos.android.data.security.*

/** Client protocol tests with synthetic HTTPS. Real MySQL/commit/restarts have separate QA tests. */
class EmissionReconciliationTest {
    private class Sessions : SessionStore {
        var value: Session? = null
        override fun read() = value
        override fun write(session: Session) { value = session }
        override fun clear() { value = null }
    }
    private class Fixture : java.io.Closeable {
        val server = MockWebServer()
        val pending = MemoryEmissionLockStore()
        val sessions = Sessions()
        val client: OkHttpClient
        val repo: DocumentsRepository
        init {
            val cert = HeldCertificate.Builder().commonName("localhost")
                .addSubjectAlternativeName("localhost").addSubjectAlternativeName("127.0.0.1").build()
            val tls = HandshakeCertificates.Builder().heldCertificate(cert).build()
            server.useHttps(tls.sslSocketFactory(), false); server.start()
            val trust = HandshakeCertificates.Builder().addTrustedCertificate(cert.certificate).build()
            client = DocumentsRepository.defaultClient().newBuilder().sslSocketFactory(trust.sslSocketFactory(), trust.trustManager).build()
            pending.acquire(PendingEmission("pending-original", server.url("/").toString(), "id:user-a"))
            repo = repository()
        }
        fun repository() = DocumentsRepository(sessions, client, emissionSafety = EmissionSafety(pending)).also { it.configure(server.url("/").toString()) }
        suspend fun login(account: String = "user-a", repository: DocumentsRepository = repo) {
            server.enqueue(json("""{"accessToken":"synthetic-access","refreshToken":"synthetic-refresh","expiresIn":3600}"""))
            server.enqueue(json("""{"id":"$account","email":"$account@example.invalid","roles":["Emisor"],"debeCambiarPassword":false}"""))
            repository.login("$account@example.invalid", "synthetic-password")
        }
        fun state(state: String, id: Long? = null, retry: Boolean = false, noEmission: Boolean = false, identity: String = "pending-original") =
            json("""{"preparacionId":"$identity","estado":"$state","documentoId":$id,"puedeReintentarMismaPreparacion":$retry,"sinEmisionDefinitiva":$noEmission}""")
        fun document() = json("""{"id":91,"folio":"QA-SYNTHETIC-91","tipoDocumento":"QA","plantilla":"QA","versionPlantilla":1,"propietario":"QA","emitidoEn":"2026-11-08","venceEl":null,"estado":"Vigente","codigoValidacion":"SYNTHETIC","datos":[]}""")
        fun requests(): List<okhttp3.mockwebserver.RecordedRequest> = (1..server.requestCount).map { server.takeRequest() }
        override fun close() { server.shutdown() }
    }
    @Test fun confirmedOperationIsRecoveredWithoutAnotherConfirmationOrPreparation() = runBlocking {
        Fixture().use { f ->
            f.login(); f.server.enqueue(f.state("Confirmada", id = 91)); f.server.enqueue(f.document())
            assertEquals(91L, f.repo.recoverPending()!!.id)
            assertEquals(EmissionStatus.AVAILABLE, f.repo.emissionSafety.status.value)
            val requests = f.requests(); assertEquals(4, requests.size)
            assertFalse(requests.any { it.path == "/api/documentos/generar" || it.path == "/api/documentos/preparar" })
        }
    }
    @Test fun recreatedRepositoryRetriesOnlyThePersistedOriginalPreparation() = runBlocking {
        Fixture().use { f ->
            val recreated = f.repository(); f.login(repository = recreated)
            f.server.enqueue(f.state("Preparada", retry = true)); f.server.enqueue(f.document().setResponseCode(201))
            assertEquals(91L, recreated.recoverPending()!!.id)
            val requests = f.requests(); val confirm = requests.single { it.path == "/api/documentos/generar" }
            assertTrue(confirm.body.readUtf8().contains("pending-original"))
            assertFalse(requests.any { it.path == "/api/documentos/preparar" })
        }
    }
    @Test fun unknownIdentifierNeverReleasesTheLockOrSendsAnotherConfirmation() = runBlocking {
        Fixture().use { f ->
            f.login(); f.server.enqueue(json("{}").setResponseCode(404))
            try { f.repo.recoverPending(); fail("Unknown must remain unresolved") } catch (e: ApiFailure) { assertEquals(404, e.status) }
            assertTrue(f.pending.locked()); assertEquals(1, f.pending.pending()!!.attempts)
            assertFalse(f.requests().any { it.path == "/api/documentos/generar" })
        }
    }
    @Test fun anotherAccountCannotEvenQueryThePreviousAccountsOperation() = runBlocking {
        Fixture().use { f ->
            f.login("user-b")
            try { f.repo.recoverPending(); fail("Different owner") } catch (_: EmissionUnresolved) { }
            assertEquals(2, f.server.requestCount); assertTrue(f.pending.locked())
        }
    }
    @Test fun definitiveExpiredWithoutEmissionReleasesOnlyAfterServerProof() = runBlocking {
        Fixture().use { f ->
            f.login(); f.server.enqueue(f.state("ExpiradaSinEmision", noEmission = true))
            assertNull(f.repo.recoverPending()); assertFalse(f.pending.locked())
            assertFalse(f.requests().any { it.path == "/api/documentos/generar" })
        }
    }
    @Test fun retryCounterRemainsBoundedAcrossRepositoryRecreation() = runBlocking {
        Fixture().use { f ->
            val existing = f.pending.pending()!!; f.pending.update(existing.copy(attempts = 3))
            val recreated = f.repository(); f.login(repository = recreated)
            repeat(3) { f.server.enqueue(f.state("Preparada", retry = true)) }
            try { recreated.recoverPending(); fail("Exhausted retries remain blocked") } catch (_: EmissionUnresolved) { }
            assertEquals(3, f.pending.pending()!!.attempts); assertTrue(f.pending.locked())
            assertFalse(f.requests().any { it.path == "/api/documentos/generar" })
        }
    }
    @Test fun wrongResponseIdentityCannotReleaseThePendingOperation() = runBlocking {
        Fixture().use { f ->
            f.login(); repeat(3) { f.server.enqueue(f.state("Confirmada", id = 91, identity = "other-operation")) }
            try { f.repo.recoverPending(); fail("Wrong identity") } catch (_: EmissionUnresolved) { }
            assertTrue(f.pending.locked()); assertFalse(f.requests().any { it.path == "/api/documentos/91" })
        }
    }
    @Test fun unavailableApiPreservesPendingIdentityAndDoesNotEmit() = runBlocking {
        Fixture().use { f ->
            f.login(); repeat(3) { f.server.enqueue(json("{}").setResponseCode(503)) }
            try { f.repo.recoverPending(); fail("Unavailable is not proof of failure") } catch (_: EmissionUnresolved) { }
            assertTrue(f.pending.locked()); assertEquals("pending-original", f.pending.pending()!!.preparationId)
            assertFalse(f.requests().any { it.path == "/api/documentos/generar" })
        }
    }
    companion object { private fun json(body: String) = MockResponse().setHeader("Content-Type", "application/json").setBody(body) }
}
