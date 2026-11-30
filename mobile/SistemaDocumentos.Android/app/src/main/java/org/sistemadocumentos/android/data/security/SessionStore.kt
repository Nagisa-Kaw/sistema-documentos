package org.sistemadocumentos.android.data.security

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import com.google.gson.Gson
import org.sistemadocumentos.android.data.dto.Session
import java.io.File
import java.io.DataInputStream
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

interface SessionStore { fun read(): Session?; fun write(session: Session); fun clear() }

class KeystoreSessionStore(context: Context) : SessionStore {
    private val file = File(context.noBackupFilesDir, "session.enc")
    private val gson = Gson()
    private fun key(): SecretKey {
        val store = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        return (store.getKey("sistemadocs.session.v1", null) as? SecretKey) ?: KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore").apply {
            init(KeyGenParameterSpec.Builder("sistemadocs.session.v1", KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM).setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).setKeySize(256).build())
        }.generateKey()
    }
    @Synchronized override fun write(session: Session) {
        val cipher = Cipher.getInstance("AES/GCM/NoPadding").apply { init(Cipher.ENCRYPT_MODE, key()) }
        val bytes = cipher.doFinal(gson.toJson(session).toByteArray(Charsets.UTF_8))
        val temporary = File(file.parentFile, "session.pending")
        try {
            temporary.outputStream().use { it.write(cipher.iv.size); it.write(cipher.iv); it.write(bytes) }
            check(temporary.renameTo(file)) { "No se pudo guardar la sesión segura." }
        } finally { temporary.delete() }
    }
    @Synchronized override fun read(): Session? {
        if (!file.exists()) return null
        return try {
            require(file.length() <= 65536)
            DataInputStream(file.inputStream()).use { input ->
                val length = input.read(); require(length == 12)
                val iv = ByteArray(length); input.readFully(iv)
                val cipher = Cipher.getInstance("AES/GCM/NoPadding").apply { init(Cipher.DECRYPT_MODE, key(), GCMParameterSpec(128, iv)) }
                gson.fromJson(String(cipher.doFinal(input.readBytes()), Charsets.UTF_8), Session::class.java)
            }
        } catch (_: Exception) { clear(); null }
    }
    @Synchronized override fun clear() {
        // Remove the decryption key even if an interrupted filesystem operation left ciphertext.
        val store = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        store.deleteEntry("sistemadocs.session.v1")
        check(file.delete() || !file.exists()) { "No se pudo retirar la sesión cifrada." }
        val pending = File(file.parentFile, "session.pending")
        check(pending.delete() || !pending.exists()) { "No se pudo retirar la sesión temporal." }
    }
}
