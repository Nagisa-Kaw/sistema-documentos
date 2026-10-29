package org.sistemadocumentos.android

import android.graphics.BitmapFactory
import android.graphics.pdf.PdfRenderer
import android.os.ParcelFileDescriptor
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.v2.createAndroidComposeRule
import androidx.test.platform.app.InstrumentationRegistry
import com.google.gson.Gson
import kotlinx.coroutines.runBlocking
import org.junit.*
import org.junit.Assert.*
import org.sistemadocumentos.android.data.dto.*
import org.sistemadocumentos.android.data.repository.ApiFailure
import org.sistemadocumentos.android.data.security.KeystoreSessionStore
import org.sistemadocumentos.android.util.QrDecoder
import java.io.File
import java.security.KeyPairGenerator
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.spec.GCMParameterSpec
import javax.crypto.spec.SecretKeySpec

/** QA fixtures are RSA-OAEP/AES-GCM encrypted to this AVD. No real credentials in assets/runner args/logs. */
@androidx.test.filters.SdkSuppress(maxSdkVersion = 36) // Espresso 3.7 InputManager reflection is incompatible with API37; native UiAutomator tests cover API37.
class DeviceQaTest {
    @get:Rule val compose = createAndroidComposeRule<MainActivity>()
    private val context get() = InstrumentationRegistry.getInstrumentation().targetContext
    private val container get() = (context.applicationContext as DocumentsApplication).container
    private val alias = "sistemadocs.qa.fixture"
    data class Account(val email: String, val password: String)
    data class Qa(val api: String, val admin: Account, val consulta: Account, val qr: String?, val code: String?, val documentId: Long)
    private fun fixture(): Qa {
        org.sistemadocumentos.android.qa.QaIsolationGate.requireApprovedBackend()
        val bytes = File(context.noBackupFilesDir, "qa.enc").readBytes()
        val store = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        val rsa = Cipher.getInstance("RSA/ECB/OAEPWithSHA-256AndMGF1Padding").apply { init(Cipher.DECRYPT_MODE, store.getKey(alias, null)) }
        val key = rsa.doFinal(bytes.copyOfRange(0, 256))
        val aes = Cipher.getInstance("AES/GCM/NoPadding").apply { init(Cipher.DECRYPT_MODE, SecretKeySpec(key, "AES"), GCMParameterSpec(128, bytes.copyOfRange(256, 268))) }
        val plain = aes.doFinal(bytes.copyOfRange(268, bytes.size))
        return try { Gson().fromJson(String(plain, Charsets.UTF_8), Qa::class.java) } finally { plain.fill(0); key.fill(0) }
    }
    @Test fun bootstrapEncryptedFixture() {
        // API37 QA-only feature; not a release credential ingestion endpoint.
        val store = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        if (!store.containsAlias(alias)) KeyPairGenerator.getInstance("RSA", "AndroidKeyStore").apply {
            initialize(KeyGenParameterSpec.Builder(alias, KeyProperties.PURPOSE_DECRYPT).setKeySize(2048)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_RSA_OAEP).setDigests(KeyProperties.DIGEST_SHA256)
                .setMgf1Digests(KeyProperties.DIGEST_SHA256).build())
        }.generateKeyPair()
        File(context.noBackupFilesDir, "qa-public.der").writeBytes(store.getCertificate(alias).publicKey.encoded)
        assertTrue(File(context.noBackupFilesDir, "qa-public.der").length() > 100)
    }
    private fun click(label: String) { compose.onNodeWithText(label, substring = false).performScrollTo().performClick() }
    private fun menu(label: String) { compose.onNodeWithText("Menú").performClick(); compose.onNodeWithText(label, substring = false).performClick() }
    private fun waitText(text: String) { compose.waitUntil(180_000) { compose.onAllNodesWithText(text, substring = true).fetchSemanticsNodes().isNotEmpty() } }
    @Test fun realNativeScreens() {
        val qa = fixture()
        container.repository.clearSession()
        compose.waitUntil(20_000) { compose.onAllNodesWithText("URL HTTPS de la API").fetchSemanticsNodes().isNotEmpty() }
        compose.onNodeWithText("URL HTTPS de la API").performTextReplacement(qa.api)
        click("Guardar servidor"); waitText("Servidor HTTPS configurado.")
        compose.onNodeWithText("Entendido").performClick()
        compose.onNodeWithText("Correo").performTextReplacement(qa.admin.email)
        compose.onNodeWithText("Contraseña", substring = false).performTextReplacement(qa.admin.password)
        click("Entrar"); waitText("Resumen del servidor")
        assertTrue(container.repository.profile.value!!.admin)
        menu("Documentos"); waitText("Buscar")
        compose.onNodeWithText("Nombre", substring = false).performTextReplacement("QA")
        click("Buscar"); waitText("resultados")
        click("Más filtros"); compose.onNodeWithText("Curso", substring = false).performScrollTo().assertExists()
        runBlocking { val result = container.repository.search(mapOf("nombre" to "QA"), 1); assertTrue(result.total > 0); assertTrue(result.elementos.size <= 25) }
        // Select a known authorized QA document through its visible folio, not sequential discovery.
        val doc = runBlocking { container.repository.document(qa.documentId) }
        compose.onNodeWithText("Folio", substring = false).performTextReplacement(doc.folio)
        click("Buscar"); waitText(doc.folio)
        click("Abrir documento"); waitText("Firmas aplicadas")
        click("Ver / descargar PDF"); waitText("Compartir PDF")
        compose.onNodeWithText("Página 1 del PDF oficial", useUnmergedTree = true).assertDoesNotExist() // image is described, not literal text
        click("Compartir PDF")
        InstrumentationRegistry.getInstrumentation().uiAutomation.performGlobalAction(android.accessibilityservice.AccessibilityService.GLOBAL_ACTION_BACK)
        menu("Escanear / validar")
        compose.onNodeWithText("Código de validación").performTextReplacement(doc.codigoValidacion)
        click("Consultar"); waitText("Documento válido")
        if (qa.qr != null) { click("URL QR"); compose.onNodeWithText("URL completa del QR").performTextReplacement(qa.qr); click("Consultar"); waitText("Documento válido") }
        menu("Lotes"); waitText("Consultar lote"); compose.onAllNodesWithText("Consultar lote")[0].performScrollTo().performClick(); waitText("El servidor procesa el lote")
        menu("Estadísticas"); waitText("Por tipo")
        menu("Firmantes"); waitText("Detalle del firmante"); compose.onAllNodesWithText("Detalle del firmante")[0].performScrollTo().performClick(); waitText("Firma / sello privados")
        menu("Generar"); waitText("Android no calcula folio")
        // Real native generation is a separate, opt-in QA test; browsing here emits nothing.
        assertTrue(KeystoreSessionStore(context).read() != null)
        val encrypted = File(context.noBackupFilesDir, "session.enc").readBytes().toString(Charsets.ISO_8859_1)
        assertFalse(encrypted.contains(qa.admin.password)); assertFalse(encrypted.contains("accessToken"))
    }
    @Test fun restoredSessionAndRolePermissions() = runBlocking {
        val qa = fixture()
        container.configure(qa.api)
        assertTrue(container.repository.restore())
        assertTrue(container.repository.profile.value!!.admin)
        val docs = container.repository.search(emptyMap(), 1); assertTrue(docs.total > 0)
        container.repository.login(qa.consulta.email, qa.consulta.password)
        assertTrue(container.repository.profile.value!!.read); assertFalse(container.repository.profile.value!!.issue)
        try { container.repository.publications(); fail("Consulta must be forbidden") } catch (e: ApiFailure) { assertEquals(403, e.status) }
        assertTrue(container.repository.logout()); assertNull(KeystoreSessionStore(context).read())
        assertTrue(container.repository.validationCode(qa.code!!).esValido)
        container.repository.login(qa.admin.email, qa.admin.password)
    }
    @Test fun nativeEmissionOneQaOnly() = runBlocking {
        val qa = fixture(); container.configure(qa.api)
        if (!container.repository.restore()) container.repository.login(qa.admin.email, qa.admin.password)
        // Persistent device marker avoids a new official document when QA is rerun.
        val marker = File(context.noBackupFilesDir, "qa-emission-id")
        if (marker.exists()) { assertNotNull(container.repository.document(marker.readText().toLong())); return@runBlocking }
        val publication = container.repository.publications().first { it.plantilla == "Constancia QR - prueba de ciclo" }
        val values = publication.variables.filter { !it.automatica }.associate { it.clave to when (it.tipo.lowercase()) {
            "numero" -> 1; "booleano" -> true; "fecha" -> "2026-10-07"; else -> if (it.clave == "NOMBRE") "QA Android nativo" else "QA Android"
        } }
        val prepared = container.repository.prepare(PrepareRequest(publication.id, values))
        val document = container.repository.confirm(ConfirmRequest(prepared.preparacionId))
        marker.writeText(document.id.toString())
        assertEquals(document.id, container.repository.confirm(ConfirmRequest(prepared.preparacionId)).id)
        val file = container.pdf.download(document.id)
        PdfRenderer(ParcelFileDescriptor.open(file, ParcelFileDescriptor.MODE_READ_ONLY)).use { assertTrue(it.pageCount > 0) }
        assertTrue(container.repository.validationCode(document.codigoValidacion).esValido)
        File(context.noBackupFilesDir, "qa-emission-folio").writeText(document.folio)
    }
}
