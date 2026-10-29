package org.sistemadocumentos.android

import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import androidx.test.platform.app.InstrumentationRegistry
import org.junit.Test
import org.junit.Assert.assertTrue
import java.io.File
import java.security.KeyPairGenerator
import java.security.KeyStore

class SecureFixtureBootstrapTest {
    @Test fun preparePublicKey() {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val alias = "sistemadocs.qa.fixture"
        val store = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        if (!store.containsAlias(alias)) KeyPairGenerator.getInstance("RSA", "AndroidKeyStore").apply {
            initialize(KeyGenParameterSpec.Builder(alias, KeyProperties.PURPOSE_DECRYPT).setKeySize(2048)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_RSA_OAEP).setDigests(KeyProperties.DIGEST_SHA256)
                .setMgf1Digests(KeyProperties.DIGEST_SHA256).build())
        }.generateKeyPair()
        File(context.noBackupFilesDir, "qa-public.der").writeBytes(store.getCertificate(alias).publicKey.encoded)
        assertTrue(File(context.noBackupFilesDir, "qa-public.der").length() > 100)
    }
}
