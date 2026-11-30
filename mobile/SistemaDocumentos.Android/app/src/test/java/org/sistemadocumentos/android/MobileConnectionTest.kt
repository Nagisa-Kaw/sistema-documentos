package org.sistemadocumentos.android

import kotlinx.coroutines.runBlocking
import okhttp3.OkHttpClient
import okhttp3.mockwebserver.MockResponse
import okhttp3.mockwebserver.MockWebServer
import okhttp3.tls.HandshakeCertificates
import okhttp3.tls.HeldCertificate
import org.junit.Assert.*
import org.junit.Test
import org.sistemadocumentos.android.data.repository.ApiFailure
import org.sistemadocumentos.android.data.repository.DocumentsRepository
import org.sistemadocumentos.android.data.security.SessionStore
import org.sistemadocumentos.android.data.dto.Session
import org.sistemadocumentos.android.di.EndpointConfiguration
import java.net.InetAddress
import java.util.concurrent.TimeUnit

class MobileConnectionTest {
    @Test fun productionIgnoresTechnicalOriginFromPreviousInstallation() {
        assertEquals("https://institution.example/", EndpointConfiguration.resolve("https://institution.example/", false, "https://localhost:17691/"))
        assertEquals("", EndpointConfiguration.resolve("", false, "https://localhost:17691/"))
    }
    @Test fun freshInstallUsesBuildOriginAndTechnicalOverrideStaysInTechnicalBuilds() {
        assertEquals("https://institution.example/", EndpointConfiguration.resolve("https://institution.example/", false, null))
        assertEquals("https://localhost:17691/", EndpointConfiguration.resolve("https://localhost:17691/", true, null))
        assertEquals("https://localhost:17692/", EndpointConfiguration.resolve("https://localhost:17691/", true, "https://localhost:17692/"))
    }
    private fun readiness(responses: List<MockResponse>, check: (DocumentsRepository, MockWebServer) -> Unit) {
        val loopback = "127.0.0.1"
        val server = MockWebServer()
        val certificate = HeldCertificate.Builder().commonName("localhost").addSubjectAlternativeName(loopback).build()
        val tls = HandshakeCertificates.Builder().heldCertificate(certificate).build()
        val trusted = HandshakeCertificates.Builder().addTrustedCertificate(certificate.certificate).build()
        server.useHttps(tls.sslSocketFactory(), false); server.start(InetAddress.getByName(loopback), 0)
        val store = object : SessionStore {
            override fun read(): Session? = null
            override fun write(session: Session) = error("Health must not write a session")
            override fun clear() = error("Health must not clear a session")
        }
        val repo = DocumentsRepository(store, OkHttpClient.Builder().sslSocketFactory(trusted.sslSocketFactory(), trusted.trustManager).retryOnConnectionFailure(false).build())
        repo.configure(server.url("/").newBuilder().host(loopback).build().toString())
        try { responses.forEach(server::enqueue); check(repo, server) } finally { server.shutdown() }
    }
    private fun response(status: Int, body: String = "{\"status\":\"Healthy\"}") = MockResponse().setResponseCode(status).setHeader("Content-Type", "application/json").setBody(body)
    @Test fun readinessRetriesTemporaryOutageWithoutCredentialsOrEmissionRequests() = readiness(listOf(response(503), response(200))) { repo, server ->
        runBlocking { repo.health() }; assertEquals(2, server.requestCount)
        repeat(2) { val request = server.takeRequest(1, TimeUnit.SECONDS)!!; assertEquals("GET", request.method); assertEquals("/health/ready", request.path); assertNull(request.getHeader("Authorization")); assertEquals(0L, request.bodySize) }
    }
    @Test fun readinessStopsAfterThreeAttempts() = readiness(List(3) { response(503) }) { repo, server ->
        try { runBlocking { repo.health() }; fail("Expected unavailable") } catch (e: ApiFailure) { assertEquals(503, e.status) }
        assertEquals(3, server.requestCount)
    }
    @Test fun readinessDoesNotRetryAuthenticationErrors() = readiness(listOf(response(403))) { repo, server ->
        try { runBlocking { repo.health() }; fail("Expected forbidden") } catch (e: ApiFailure) { assertEquals(403, e.status) }
        assertEquals(1, server.requestCount)
    }
    @Test fun readinessRejectsSuccessfulHtmlOrUnhealthyPayload() = readiness(listOf(response(200, "{\"status\":\"Unhealthy\"}"))) { repo, server ->
        try { runBlocking { repo.health() }; fail("Expected invalid health payload") } catch (e: ApiFailure) { assertEquals(502, e.status) }
        assertEquals(1, server.requestCount)
    }
}
