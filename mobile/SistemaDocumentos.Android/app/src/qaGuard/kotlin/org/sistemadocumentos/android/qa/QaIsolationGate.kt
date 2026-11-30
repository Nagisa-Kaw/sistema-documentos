package org.sistemadocumentos.android.qa

import android.content.Context
import android.os.Build
import com.google.gson.JsonParser
import java.io.File
import java.net.URI
import java.security.KeyStore
import java.security.MessageDigest
import java.security.Signature
import java.security.cert.CertificateFactory
import java.security.cert.X509Certificate
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit
import javax.net.ssl.HttpsURLConnection
import javax.net.ssl.SSLContext
import javax.net.ssl.TrustManagerFactory

/** Test-only; absent, expired or invalid host attestation keeps instrumentation blocked. */
object QaIsolationGate {
    private data class Approval(val context: Context, val origin: String, val expires: Long)
    private data class Pending(val context: Context, val origin: String, val expires: Long,
        val root: X509Certificate, val leafHash: String)
    @Volatile private var approval: Approval? = null
    @Volatile private var pending: Pending? = null
    private const val blocked = "Instrumentación bloqueada: falta acreditar API/base/storage QA. " +
        "No se permite acceder a sistema_documentos, sistema_documentos_clean_20261014_01a13d35 ni a otro destino sin verificar."

    private fun hash(bytes: ByteArray) = MessageDigest.getInstance("SHA-256").digest(bytes)
        .joinToString("") { "%02X".format(it.toInt() and 255) }

    internal fun verifyLocalProofBeforeApplication(context: Context, expectedRootHash: String) {
        check(approval == null && pending == null) { "La acreditación no se reemplaza dentro del proceso." }
        var stage = "signed-proof"
        try {
            require(expectedRootHash.matches(Regex("[A-F0-9]{64}")))
            require(context.packageName in listOf("org.sistemadocumentos.android", "org.sistemadocumentos.android.qa") && Build.HARDWARE == "ranchu")
            val assets = context.createPackageContext(context.packageName + ".test", 0).assets
            val payload = assets.open("qa-proof.json").use { it.readBytes() }
            require(payload.size in 100..16384)
            val signature = assets.open("qa-proof.sig").use { it.readBytes() }
            val rootBytes = assets.open("qa-root.cer").use { it.readBytes() }
            require(hash(rootBytes) == expectedRootHash)
            val root = CertificateFactory.getInstance("X.509").generateCertificate(rootBytes.inputStream()) as X509Certificate
            root.checkValidity(); require(root.basicConstraints >= 0)
            require(Signature.getInstance("SHA256withRSA").run { initVerify(root.publicKey); update(payload); verify(signature) })
            val proof = JsonParser.parseString(String(payload, Charsets.UTF_8)).asJsonObject
            val api = proof["api"].asString
            require(org.sistemadocumentos.android.BuildConfig.API_ORIGIN.let { it.isBlank() || it == api })
            val uri = URI(api)
            require(uri.scheme == "https" && uri.host in listOf("localhost", "127.0.0.1") && uri.port in 17000..17999 &&
                uri.rawPath == "/" && uri.rawQuery == null && uri.rawFragment == null && uri.rawUserInfo == null)
            require(proof["version"].asInt == 1 && proof["syntheticData"].asBoolean && proof["protectedDatabasesDenied"].asBoolean)
            // Two explicit synthetic QA families. UUID, process/config/path hashes,
            // signed proof, certificate pin and readiness remain mandatory.
            require(proof["database"].asString.matches(Regex("sistemadocs_(audit|v1)_qa_[0-9]{8}")) && proof["mysqlPort"].asInt in 33000..33999)
            require(proof["serverUuid"].asString.matches(Regex("[a-f0-9-]{36}")))
            for (field in listOf("storageRootSHA256", "keysRootSHA256", "configSHA256", "serverCertSHA256", "apkSHA256"))
                require(proof[field].asString.matches(Regex("[A-F0-9]{64}")))
            val now = System.currentTimeMillis() / 1000
            val expires = proof["expiresEpoch"].asLong
            require(proof["createdEpoch"].asLong in (now - 21600)..(now + 60) && expires > now && expires <= now + 21660)
            stage = "apk-and-local-state"
            require(hash(File(context.applicationInfo.sourceDir).readBytes()) == proof["apkSHA256"].asString)
            val storedOrigin = context.getSharedPreferences("public-settings", Context.MODE_PRIVATE).getString("api-origin", "").orEmpty()
            require(storedOrigin.isBlank() || storedOrigin == api)
            when (proof["phase"].asString) {
                "bootstrap" -> {
                    require(storedOrigin.isBlank())
                    require(listOf("session.enc", "qa.enc", "emission-unresolved.lock", "emission-pending.enc").none { File(context.noBackupFilesDir, it).exists() })
                }
                "functional" -> {
                    require(hash(File(context.noBackupFilesDir, "qa-public.der").readBytes()) == proof["fixturePublicKeySHA256"].asString)
                    require(hash(File(context.noBackupFilesDir, "qa.enc").readBytes()) == proof["encryptedFixtureSHA256"].asString)
                }
                else -> error("Fase no admitida")
            }
            pending = Pending(context, api, expires, root, proof["serverCertSHA256"].asString)
        } catch (e: Exception) {
            pending = null
            reject(stage, e)
        }
    }

    // Local proof restricts saved origins before Application creation.
    // No fixture or functional test may run until the private-CA HTTPS probe succeeds.
    internal fun verifyReadinessAndApprove() {
        val verified = pending ?: throw SecurityException(blocked)
        try {
            require(System.currentTimeMillis() / 1000 < verified.expires)
            val executor = Executors.newSingleThreadExecutor()
            try {
                executor.submit<Boolean> {
                    val store = KeyStore.getInstance(KeyStore.getDefaultType()).apply { load(null); setCertificateEntry("qa", verified.root) }
                    val managers = TrustManagerFactory.getInstance(TrustManagerFactory.getDefaultAlgorithm()).apply { init(store) }
                    val ssl = SSLContext.getInstance("TLS").apply { init(null, managers.trustManagers, null) }
                    val connection = URI(verified.origin + "health/ready").toURL().openConnection() as HttpsURLConnection
                    try {
                        connection.sslSocketFactory = ssl.socketFactory
                        connection.connectTimeout = 5000; connection.readTimeout = 5000; connection.instanceFollowRedirects = false
                        require(connection.responseCode == 200)
                        require(hash(connection.serverCertificates.first().encoded) == verified.leafHash)
                        val body = connection.inputStream.bufferedReader().use { it.readText() }
                        require(body.length < 4096 && JsonParser.parseString(body).asJsonObject["status"].asString == "Healthy")
                        true
                    } finally { connection.disconnect() }
                }.get(12, TimeUnit.SECONDS)
            } finally { executor.shutdownNow() }
            approval = Approval(verified.context, verified.origin, verified.expires)
            pending = null
            requireApprovedBackend()
        } catch (e: Exception) {
            pending = null
            reject("https-readiness", e)
        }
    }

    private fun reject(stage: String, e: Exception): Nothing {
        approval = null
        android.util.Log.e("SistemaDocsQaGate", "Attestation failed at $stage")
        generateSequence(e as Throwable) { it.cause }.take(6).forEach {
            android.util.Log.e("SistemaDocsQaGate", "${it.javaClass.name}: ${it.message}")
        }
        throw SecurityException(blocked, e)
    }

    fun requireApprovedBackend() {
        val approved = approval ?: throw SecurityException(blocked)
        if (System.currentTimeMillis() / 1000 >= approved.expires) throw SecurityException(blocked)
        val stored = approved.context.getSharedPreferences("public-settings", Context.MODE_PRIVATE).getString("api-origin", "").orEmpty()
        if (stored.isNotBlank() && stored != approved.origin) throw SecurityException(blocked)
    }

    fun requireApprovedOrigin(origin: String) {
        requireApprovedBackend()
        if (origin != approval!!.origin) throw SecurityException(blocked)
    }
}
