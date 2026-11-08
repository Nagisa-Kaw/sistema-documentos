package org.sistemadocumentos.android.data.security

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import com.google.gson.Gson
import java.io.DataInputStream
import java.io.File
import java.io.FileOutputStream
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

/** Separate key and storage from the login session: logout never destroys reconciliation. */
class KeystoreEmissionLockStore(context: Context) : EmissionLockStore {
    private val file = File(context.noBackupFilesDir, "emission-pending.enc")
    private val legacy = File(context.noBackupFilesDir, "emission-unresolved.lock")
    private val gson = Gson()
    private fun key(): SecretKey {
        val keys = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        return (keys.getKey("sistemadocs.emission.v1", null) as? SecretKey) ?: KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore").apply {
            init(KeyGenParameterSpec.Builder("sistemadocs.emission.v1", KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM).setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).setKeySize(256).build())
        }.generateKey()
    }
    @Synchronized override fun locked() = file.exists() || legacy.exists()
    @Synchronized override fun acquire() = error("An operation identity is required before transmission.")
    @Synchronized override fun acquire(pending: PendingEmission) {
        check(!locked())
        write(pending)
    }
    @Synchronized override fun pending(): PendingEmission? {
        if (!file.exists()) return null // Never invent an ID for a legacy unresolved latch.
        return try {
            require(file.length() in 30..65536)
            DataInputStream(file.inputStream()).use { input ->
                require(input.read() == 12)
                val iv = ByteArray(12); input.readFully(iv)
                val cipher = Cipher.getInstance("AES/GCM/NoPadding").apply { init(Cipher.DECRYPT_MODE, key(), GCMParameterSpec(128, iv)) }
                val bytes = cipher.doFinal(input.readBytes())
                try {
                    gson.fromJson(String(bytes, Charsets.UTF_8), PendingEmission::class.java).also {
                        require(it.preparationId.isNotBlank() && it.origin.isNotBlank() && it.owner.isNotBlank() && it.attempts in 1..3)
                    }
                } finally { bytes.fill(0) }
            }
        } catch (_: Exception) { null } // Ciphertext and latch remain; failure never authorizes issuance.
    }
    @Synchronized override fun update(pending: PendingEmission) {
        check(this.pending()?.sameOperation(pending) == true)
        write(pending)
    }
    private fun write(pending: PendingEmission) {
        require(pending.preparationId.length in 1..128 && pending.origin.length in 1..2048 && pending.owner.length in 1..320 && pending.attempts in 1..3)
        val bytes = gson.toJson(pending).toByteArray(Charsets.UTF_8)
        val temporary = File(file.parentFile, "emission-pending.tmp")
        try {
            val cipher = Cipher.getInstance("AES/GCM/NoPadding").apply { init(Cipher.ENCRYPT_MODE, key()) }
            val encrypted = cipher.doFinal(bytes)
            FileOutputStream(temporary).use { it.write(cipher.iv.size); it.write(cipher.iv); it.write(encrypted); it.fd.sync() }
            check(temporary.renameTo(file)) { "No se pudo conservar la operación pendiente." }
        } finally { bytes.fill(0); temporary.delete() }
    }
    @Synchronized override fun release() {
        if (legacy.exists() && !legacy.delete()) error("No se pudo liberar el bloqueo anterior.")
        if (file.exists() && !file.delete()) error("No se pudo liberar la operación confirmada.")
        // Keep the independent key: another session must not invalidate pending state.
    }
}
