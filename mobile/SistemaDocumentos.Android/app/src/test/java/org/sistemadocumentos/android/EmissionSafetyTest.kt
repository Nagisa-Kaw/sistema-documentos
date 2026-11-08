package org.sistemadocumentos.android

import kotlinx.coroutines.runBlocking
import okhttp3.OkHttpClient
import okhttp3.mockwebserver.MockResponse
import okhttp3.mockwebserver.MockWebServer
import okhttp3.mockwebserver.SocketPolicy
import okhttp3.tls.HandshakeCertificates
import okhttp3.tls.HeldCertificate
import org.junit.Assert.*
import org.junit.Rule
import org.junit.Test
import org.junit.rules.TemporaryFolder
import org.sistemadocumentos.android.data.dto.*
import org.sistemadocumentos.android.data.repository.DocumentsRepository
import org.sistemadocumentos.android.data.security.*
import java.io.File
import java.io.IOException
import java.net.InetAddress
import java.util.concurrent.TimeUnit

class EmissionSafetyTest {
    @get:Rule val temporary = TemporaryFolder()
    private fun guard(file: File) = EmissionSafety(FileEmissionLockStore(file))

    @Test fun restartAndNewInstancesRemainBlockedWithoutStoringDocumentOrCredentials() {
        val file = File(temporary.root, "unresolved.lock")
        val first = guard(file); val ticket = first.begin(); first.uncertain(ticket)
        assertEquals(EmissionStatus.UNRESOLVED, guard(file).status.value)
        assertEquals(0, file.length())
        assertThrows(EmissionUnresolved::class.java) { guard(file).begin() }
    }
    @Test fun onlyConfirmedActiveAttemptUnlocks() {
        val safety = guard(File(temporary.root, "unresolved.lock")); val ticket = safety.begin()
        assertThrows(IllegalStateException::class.java) { safety.confirmed("other attempt") }
        assertThrows(EmissionUnresolved::class.java) { safety.begin() }
        safety.confirmed(ticket); assertEquals(EmissionStatus.AVAILABLE, safety.status.value)
    }
    @Test fun unreadableOrCorruptExistingLatchNeverMeansAvailable() {
        val file = temporary.newFile("corrupt.lock"); file.writeText("not a valid success response")
        assertThrows(EmissionUnresolved::class.java) { guard(file).requireAvailable() }
    }
    @Test fun failureToPersistLatchPreventsSending() {
        val parent = temporary.newFile("not-a-directory")
        val safety = guard(File(parent, "unresolved.lock"))
        assertThrows(IllegalStateException::class.java) { safety.begin() }
        assertEquals(EmissionStatus.UNRESOLVED, safety.status.value)
    }
    @Test fun timeoutAfterPostNeverSendsAnotherConfirmationOrPreparationEvenAfterLogoutAndRestart() = runBlocking {
        val server = MockWebServer()
        val cert = HeldCertificate.Builder().commonName("localhost").addSubjectAlternativeName("localhost").addSubjectAlternativeName("127.0.0.1").build()
        val tls = HandshakeCertificates.Builder().heldCertificate(cert).build()
        val trusted = HandshakeCertificates.Builder().addTrustedCertificate(cert.certificate).build()
        server.useHttps(tls.sslSocketFactory(), false)
        server.start(InetAddress.getByName("127.0.0.1"), 24150)
        try {
            val store = object : SessionStore {
                var value: Session? = null
                override fun read() = value
                override fun write(session: Session) { value = session }
                override fun clear() { value = null }
            }
            val client = OkHttpClient.Builder().sslSocketFactory(trusted.sslSocketFactory(), trusted.trustManager)
                .retryOnConnectionFailure(false).readTimeout(500, TimeUnit.MILLISECONDS).callTimeout(2, TimeUnit.SECONDS).build()
            val file = File(temporary.root, "unresolved.lock")
            val repo = DocumentsRepository(store, client, emissionSafety = guard(file)); repo.configure(server.url("/").toString())
            fun json(body: String) = MockResponse().setHeader("Content-Type", "application/json").setBody(body)
            server.enqueue(json("""{"accessToken":"synthetic-access","refreshToken":"synthetic-refresh","expiresIn":900}"""))
            server.enqueue(json("""{"email":"unit@example.invalid","roles":["Emisor"]}"""))
            repo.login("unit@example.invalid", "synthetic-only")
            server.takeRequest(); server.takeRequest()
            server.enqueue(MockResponse().setSocketPolicy(SocketPolicy.NO_RESPONSE))
            try { repo.confirm(ConfirmRequest("unit-preparation")); fail("timeout expected") } catch (_: IOException) { }
            assertEquals("/api/documentos/generar", server.takeRequest().path)
            assertEquals(EmissionStatus.UNRESOLVED, repo.emissionSafety.status.value)
            try { repo.confirm(ConfirmRequest("unit-preparation")); fail("second POST must be blocked") } catch (_: EmissionUnresolved) { }
            repo.clearSession()
            val restored = DocumentsRepository(store, client, emissionSafety = guard(file)); restored.configure(server.url("/").toString())
            try { restored.prepare(PrepareRequest(1, emptyMap())); fail("new preparation must be blocked") } catch (_: EmissionUnresolved) { }
            assertEquals(3, server.requestCount)
        } finally { server.shutdown() }
    }
}
