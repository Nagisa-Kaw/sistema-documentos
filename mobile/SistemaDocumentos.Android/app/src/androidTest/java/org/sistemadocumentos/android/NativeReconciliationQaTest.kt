package org.sistemadocumentos.android

import androidx.test.platform.app.InstrumentationRegistry
import com.google.gson.Gson
import com.google.gson.JsonParser
import kotlinx.coroutines.runBlocking
import okhttp3.OkHttpClient
import org.junit.Assert.*
import org.junit.Test
import org.sistemadocumentos.android.data.dto.*
import org.sistemadocumentos.android.data.repository.DocumentsRepository
import org.sistemadocumentos.android.data.security.*
import java.io.File
import java.io.IOException
import java.util.concurrent.atomic.AtomicBoolean

/** Two explicit runner invocations with an OS process stop/API restart between them.
 * Only a freshly attested synthetic QA fixture can reach either test. A failed
 * test preserves its pending identity; no cleanup resets an unresolved emission.
 */
class NativeReconciliationQaTest {
    private val context get() = InstrumentationRegistry.getInstrumentation().targetContext
    private val marker get() = File(context.noBackupFilesDir, "qa-reconciliation-observation.json")
    data class Observation(val operation: String, val expectedDocument: Long, val phase: String, val nativePid: Int = android.os.Process.myPid())
    @Test fun loseResponseAfterRealCommitAndPreserveEncryptedIdentity() = runBlocking {
        val qa=QaFixture.read()
        check(!marker.exists()) { "Reconcile the existing QA operation before another test issuance." }
        val pending=KeystoreEmissionLockStore(context);check(!pending.locked())
        val drop=AtomicBoolean(true)
        var observed: Long?=null
        val client=DocumentsRepository.defaultClient().newBuilder().addInterceptor { chain ->
            val response=chain.proceed(chain.request())
            if(chain.request().url.encodedPath=="/api/documentos/generar" && drop.compareAndSet(true,false)) {
                check(response.code==201)
                // Test observer only; the app's recovery never reads this result.
                observed=JsonParser.parseString(response.peekBody(65536).string()).asJsonObject["id"].asLong
                response.close();throw IOException("Synthetic response loss after the server committed")
            }
            response
        }.build()
        val repo=DocumentsRepository(KeystoreSessionStore(context),client,emissionSafety=EmissionSafety(pending))
        repo.configure(qa.api);repo.login(qa.admin.email,qa.admin.password)
        val pub=repo.publications().single{it.id==qa.publicationId}
        val values=pub.variables.filter{!it.automatica}.associate { it.clave to when(it.tipo.lowercase()) {
            "numero"->70;"fecha"->"2026-11-08";"booleano"->true;else->"DEMO QA NATIVE RECOVERY SIN VALIDEZ OFICIAL"
        } }
        val prepared=repo.prepare(PrepareRequest(pub.id,values))
        marker.writeText(Gson().toJson(Observation(prepared.preparacionId,0,"prepared-not-transmitted")))
        try { repo.confirm(ConfirmRequest(prepared.preparacionId));fail("A lost response must stay uncertain") }
        catch(expected: IOException) { }
        assertNotNull("The server response was really observed before loss",observed)
        assertEquals(EmissionStatus.UNRESOLVED,repo.emissionSafety.status.value)
        assertEquals(prepared.preparacionId,KeystoreEmissionLockStore(context).pending()!!.preparationId)
        marker.writeText(Gson().toJson(Observation(prepared.preparacionId,observed!!,"committed-response-lost")))
        // Logout destroys session material but must preserve the independent key.
        assertTrue(repo.logout())
        assertTrue(KeystoreEmissionLockStore(context).locked())
        assertEquals(prepared.preparacionId,KeystoreEmissionLockStore(context).pending()!!.preparationId)
    }
    @Test fun recoverOriginalIdentityAfterAppProcessAndApiRestart() = runBlocking {
        val qa=QaFixture.read()
        val observation=Gson().fromJson(marker.readText(),Observation::class.java)
        check(observation.phase=="committed-response-lost" && observation.expectedDocument>0)
        val pending=KeystoreEmissionLockStore(context)
        assertTrue(pending.locked());assertEquals(observation.operation,pending.pending()!!.preparationId)
        val client=DocumentsRepository.defaultClient().newBuilder().addInterceptor { chain ->
            check(chain.request().url.encodedPath !in listOf("/api/documentos/preparar","/api/documentos/generar")) {
                "Confirmed recovery must not prepare or confirm a second issuance."
            }
            chain.proceed(chain.request())
        }.build()
        val repo=DocumentsRepository(KeystoreSessionStore(context),client,emissionSafety=EmissionSafety(pending))
        assertEquals(EmissionStatus.UNRESOLVED,repo.emissionSafety.status.value)
        repo.configure(qa.api);repo.login(qa.admin.email,qa.admin.password)
        val document=repo.recoverPending()
        assertNotNull(document);assertEquals(observation.expectedDocument,document!!.id)
        assertEquals(EmissionStatus.AVAILABLE,repo.emissionSafety.status.value)
        assertFalse(KeystoreEmissionLockStore(context).locked())
        marker.writeText(Gson().toJson(observation.copy(phase="reconciled-original-after-restarts")))
    }

    private val offlineMarker get() = File(context.noBackupFilesDir, "qa-reconciliation-offline-observation.json")
    @Test fun retainOriginalWhenApiActuallyStopsBeforeConfirmation() = runBlocking {
        val qa=QaFixture.read()
        val pending=KeystoreEmissionLockStore(context);check(!pending.locked())
        val repo=DocumentsRepository(KeystoreSessionStore(context),emissionSafety=EmissionSafety(pending))
        repo.configure(qa.api);repo.login(qa.admin.email,qa.admin.password)
        val pub=repo.publications().single{it.id==qa.publicationId}
        val values=pub.variables.filter{!it.automatica}.associate{it.clave to "DEMO QA API OFFLINE SAME ID"}
        val operation=if(offlineMarker.exists()) {
            val previous=Gson().fromJson(offlineMarker.readText(),Observation::class.java)
            check(previous.phase=="prepared-waiting-api-offline" && previous.expectedDocument==0L)
            previous.operation // Host failed before any confirmation; reuse exact identity.
        } else repo.prepare(PrepareRequest(pub.id,values)).preparacionId
        offlineMarker.writeText(Gson().toJson(Observation(operation,0,"prepared-waiting-api-offline")))
        val signal=File(context.noBackupFilesDir,"qa-offline-host-stopped")
        val deadline=android.os.SystemClock.uptimeMillis()+90000
        while(!signal.exists() && android.os.SystemClock.uptimeMillis()<deadline) kotlinx.coroutines.delay(100)
        check(signal.exists()){"Host did not attest the owned QA API stop; no confirmation sent."}
        try{repo.confirm(ConfirmRequest(operation));fail("Stopped API must not confirm")}
        catch(expected:IOException){}
        assertEquals(EmissionStatus.UNRESOLVED,repo.emissionSafety.status.value)
        try{repo.recoverPending();fail("Offline reconciliation cannot release the latch")}
        catch(expected:EmissionUnresolved){}
        assertTrue(pending.locked());assertEquals(operation,pending.pending()!!.preparationId)
        try{repo.prepare(PrepareRequest(pub.id,values));fail("A second preparation must be blocked while unresolved")}
        catch(expected:EmissionUnresolved){}
        offlineMarker.writeText(Gson().toJson(Observation(operation,0,"original-persisted-api-unavailable")))
    }
    @Test fun retryPersistedPreparationAfterAppAndApiRestartWithoutNewIdentity() = runBlocking {
        val qa=QaFixture.read();val observation=Gson().fromJson(offlineMarker.readText(),Observation::class.java)
        check(observation.phase=="original-persisted-api-unavailable")
        val pending=KeystoreEmissionLockStore(context);assertTrue(pending.locked())
        assertEquals(observation.operation,pending.pending()!!.preparationId)
        val sends=java.util.concurrent.atomic.AtomicInteger(0)
        val client=DocumentsRepository.defaultClient().newBuilder().addInterceptor{chain->
            check(chain.request().url.encodedPath!="/api/documentos/preparar"){"A restart must not create another preparation"}
            if(chain.request().url.encodedPath=="/api/documentos/generar"){
                val buffer=okio.Buffer();requireNotNull(chain.request().body).writeTo(buffer)
                assertEquals(observation.operation,JsonParser.parseString(buffer.readUtf8()).asJsonObject["preparacionId"].asString)
                assertEquals(1,sends.incrementAndGet())
            }
            chain.proceed(chain.request())
        }.build()
        val repo=DocumentsRepository(KeystoreSessionStore(context),client,emissionSafety=EmissionSafety(pending))
        repo.configure(qa.api);repo.login(qa.admin.email,qa.admin.password)
        val document=repo.recoverPending();assertNotNull(document);assertTrue(document!!.id>0)
        assertEquals(1,sends.get());assertEquals(EmissionStatus.AVAILABLE,repo.emissionSafety.status.value);assertFalse(pending.locked())
        offlineMarker.writeText(Gson().toJson(Observation(observation.operation,document.id,"same-identity-retried-after-restarts")))
    }
}
