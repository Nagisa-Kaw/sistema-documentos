package org.sistemadocumentos.android

import android.graphics.Bitmap
import android.graphics.Color
import android.graphics.pdf.PdfRenderer
import android.os.ParcelFileDescriptor
import androidx.test.platform.app.InstrumentationRegistry
import kotlinx.coroutines.runBlocking
import org.junit.Test
import org.junit.Assert.*
import org.sistemadocumentos.android.data.dto.*
import org.sistemadocumentos.android.data.repository.ApiFailure
import org.sistemadocumentos.android.data.security.KeystoreSessionStore
import org.sistemadocumentos.android.util.QrDecoder
import java.io.File

class NativeApiQaTest {
    private val context get() = InstrumentationRegistry.getInstrumentation().targetContext
    private val container get() = (context.applicationContext as DocumentsApplication).container
    @Test fun httpsSessionPdfQrAndPermissions() = runBlocking {
        val qa = QaFixture.read(); container.configure(qa.api)
        val repo = container.repository
        repo.login(qa.admin.email, qa.admin.password)
        assertTrue(repo.profile.value!!.admin)
        assertEquals(true, repo.profile.value!!.accesoGlobalInstitucional)
        assertTrue(repo.profile.value!!.institutionalScope.contains("global"))
        assertTrue(KeystoreSessionStore(context).read() != null)
        val restored = org.sistemadocumentos.android.data.repository.DocumentsRepository(KeystoreSessionStore(context))
        restored.configure(qa.api); assertTrue(restored.restore())
        assertTrue(repo.dashboard().generados > 0)
        assertTrue(repo.search(mapOf("nombre" to "QA"), 1).total > 0)
        val doc = repo.document(qa.documentId)
        assertNotNull(repo.signatures(doc.id))
        val pdf = container.pdf.download(doc.id)
        PdfRenderer(ParcelFileDescriptor.open(pdf, ParcelFileDescriptor.MODE_READ_ONLY)).use { assertTrue(it.pageCount > 0) }
        val share = container.pdf.share(pdf); assertNotNull(share)
        assertTrue(repo.validationCode(doc.codigoValidacion).esValido)
        assertTrue(repo.documentValidation(doc.id).esValido)
        val lots = repo.lots(); assertTrue(lots.isNotEmpty()); assertNotNull(repo.lot(lots.first().id))
        assertTrue(repo.signers().isNotEmpty())
        val signer = repo.signers().firstOrNull { it.firmas.isNotEmpty() }
        if (signer != null) repo.signatureImage(signer.firmas.first().id, false).use { assertTrue(it.contentLength() > 0) }
        repo.login(qa.consulta.email, qa.consulta.password)
        assertFalse(repo.profile.value!!.issue)
        assertNotNull(repo.profile.value!!.institucionId)
        // Existing API policy allows Consulta to READ publications, never to prepare/issue.
        val readable = repo.publications(); assertTrue(readable.isNotEmpty())
        try { repo.prepare(PrepareRequest(readable.first().id, mapOf("NOMBRE" to "QA permiso"))); fail("Forbidden expected") }
        catch (e: ApiFailure) { assertEquals(403, e.status) }
        assertTrue(repo.logout()); assertNull(KeystoreSessionStore(context).read())
        assertTrue(repo.validationCode(doc.codigoValidacion).esValido)
        repo.login(qa.admin.email, qa.admin.password)
    }
    @Test fun passwordChangeRevokesSessionAndRequiresNewCredentials() = runBlocking {
        val qa = QaFixture.read(); container.configure(qa.api)
        val repo = container.repository
        val temporary = "Qa#" + java.util.UUID.randomUUID().toString() + "aA1"
        repo.login(qa.consulta.email, qa.consulta.password)
        repo.changePassword(PasswordRequest(qa.consulta.password, temporary, temporary))
        try {
            assertNull(repo.profile.value)
            assertNull(KeystoreSessionStore(context).read())
            try { repo.login(qa.consulta.email, qa.consulta.password); fail("Old password accepted") }
            catch (e: ApiFailure) { assertEquals(401, e.status) }
            repo.login(qa.consulta.email, temporary)
            assertTrue(repo.profile.value!!.read)
        } finally {
            // Restore only the synthetic candidate-QA account for the following regression tests.
            if (repo.profile.value == null) repo.login(qa.consulta.email, temporary)
            repo.changePassword(PasswordRequest(temporary, qa.consulta.password, qa.consulta.password))
        }
        repo.login(qa.consulta.email, qa.consulta.password)
    }
    @Test fun oneQaEmissionServerPdfAndRealQr() = runBlocking {
        val qa = QaFixture.read(); container.configure(qa.api)
        val repo = container.repository
        if (!repo.restore()) repo.login(qa.admin.email, qa.admin.password)
        val marker = File(context.noBackupFilesDir, "qa-emission-id")
        val document = if (marker.exists()) repo.document(marker.readText().toLong()) else {
            val publication = repo.publications().single { it.id == qa.publicationId }
            val values = publication.variables.filter { !it.automatica }.associate { it.clave to when (it.tipo.lowercase()) {
                "numero" -> 1; "booleano" -> true; "fecha" -> "2026-10-07"; else -> if (it.clave == "NOMBRE") "QA Android nativo" else "QA Android"
            } }
            val prepared = repo.prepare(PrepareRequest(publication.id, values))
            val doc = repo.confirm(ConfirmRequest(prepared.preparacionId))
            marker.writeText(doc.id.toString()); assertEquals(doc.id, repo.confirm(ConfirmRequest(prepared.preparacionId)).id); doc
        }
        val pdf = container.pdf.download(document.id)
        val decoded = PdfRenderer(ParcelFileDescriptor.open(pdf, ParcelFileDescriptor.MODE_READ_ONLY)).use { renderer ->
            assertTrue(renderer.pageCount > 0)
            renderer.openPage(0).use { page ->
                val bitmap = Bitmap.createBitmap(page.width * 3, page.height * 3, Bitmap.Config.ARGB_8888)
                try {
                    bitmap.eraseColor(Color.WHITE); page.render(bitmap, null, null, PdfRenderer.Page.RENDER_MODE_FOR_DISPLAY)
                    val pixels = IntArray(bitmap.width * bitmap.height); bitmap.getPixels(pixels, 0, bitmap.width, 0, 0, bitmap.width, bitmap.height)
                    QrDecoder.decodeLuma(ByteArray(pixels.size) { ((Color.red(pixels[it]) * 299 + Color.green(pixels[it]) * 587 + Color.blue(pixels[it]) * 114) / 1000).toByte() }, bitmap.width, bitmap.height).also { value -> if(value==null) java.io.FileOutputStream(File(context.noBackupFilesDir,"qa-qr-decode-failure.png")).use { bitmap.compress(Bitmap.CompressFormat.PNG,100,it) } }
                } finally { bitmap.recycle() }
            }
        }
        assertNotNull(decoded); assertTrue(repo.validationQr(decoded!!).esValido)
        assertTrue(repo.validationCode(document.codigoValidacion).esValido)
        File(context.noBackupFilesDir, "qa-emission-folio").writeText(document.folio)
    }
}
