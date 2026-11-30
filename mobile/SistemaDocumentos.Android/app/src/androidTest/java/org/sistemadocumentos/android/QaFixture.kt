package org.sistemadocumentos.android

import androidx.test.platform.app.InstrumentationRegistry
import com.google.gson.Gson
import java.io.File
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.spec.GCMParameterSpec
import javax.crypto.spec.SecretKeySpec
import javax.crypto.spec.OAEPParameterSpec
import javax.crypto.spec.PSource
import java.security.spec.MGF1ParameterSpec

object QaFixture {
    data class Account(val email: String, val password: String)
    data class Data(val api: String, val admin: Account, val consulta: Account, val qr: String?, val code: String?, val documentId: Long, val publicationId: Long)
    fun read(): Data {
        org.sistemadocumentos.android.qa.QaIsolationGate.requireApprovedBackend()
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val bytes = File(context.noBackupFilesDir, "qa.enc").readBytes()
        val store = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        val rsa = Cipher.getInstance("RSA/ECB/OAEPWithSHA-256AndMGF1Padding").apply { init(Cipher.DECRYPT_MODE, store.getKey("sistemadocs.qa.fixture", null), OAEPParameterSpec("SHA-256", "MGF1", MGF1ParameterSpec.SHA256, PSource.PSpecified.DEFAULT)) }
        val key = rsa.doFinal(bytes.copyOfRange(0, 256))
        val aes = Cipher.getInstance("AES/GCM/NoPadding").apply { init(Cipher.DECRYPT_MODE, SecretKeySpec(key, "AES"), GCMParameterSpec(128, bytes.copyOfRange(256, 268))) }
        val plain = aes.doFinal(bytes.copyOfRange(268, bytes.size))
        return try { Gson().fromJson(String(plain, Charsets.UTF_8), Data::class.java).also { org.sistemadocumentos.android.qa.QaIsolationGate.requireApprovedOrigin(it.api); require(it.publicationId > 0) } } finally { plain.fill(0); key.fill(0) }
    }
}
