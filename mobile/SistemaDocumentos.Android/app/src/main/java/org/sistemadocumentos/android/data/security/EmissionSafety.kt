package org.sistemadocumentos.android.data.security

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.asStateFlow
import java.io.File
import java.io.FileOutputStream
import java.io.IOException
import java.util.UUID

interface EmissionLockStore {
    fun locked(): Boolean
    fun acquire()
    fun release()
}

/** A safety latch, not a persisted idempotency key or proof of an API result. No document/user data. */
class FileEmissionLockStore(private val file: File) : EmissionLockStore {
    override fun locked() = file.exists()
    override fun acquire() {
        check(file.parentFile?.mkdirs() == true || file.parentFile?.isDirectory == true)
        if (!file.createNewFile()) throw EmissionUnresolved()
        // Persist the latch BEFORE a confirmation can leave this process.
        FileOutputStream(file).use { it.fd.sync() }
    }
    override fun release() {
        if (file.exists() && !file.delete()) throw IOException("No se pudo liberar el bloqueo local de emisión.")
    }
}

class MemoryEmissionLockStore : EmissionLockStore {
    private var value = false
    override fun locked() = value
    override fun acquire() { check(!value); value = true }
    override fun release() { value = false }
}

class EmissionUnresolved : IllegalStateException(
    "Hay una emisión sin reconciliar. Un error de conexión no confirma que haya fallado. " +
        "No se permite preparar ni emitir otro documento; solicita la revisión de la operación anterior."
)

enum class EmissionStatus { AVAILABLE, SENDING, UNRESOLVED }

class EmissionSafety(private val store: EmissionLockStore) {
    private val _status = MutableStateFlow(if (store.locked()) EmissionStatus.UNRESOLVED else EmissionStatus.AVAILABLE)
    val status = _status.asStateFlow()
    private var attempt: String? = null
    @Synchronized fun requireAvailable() {
        if (_status.value != EmissionStatus.AVAILABLE || store.locked()) throw EmissionUnresolved()
    }
    @Synchronized fun begin(): String {
        requireAvailable()
        try { store.acquire() }
        catch (e: Exception) { _status.value = EmissionStatus.UNRESOLVED; throw e }
        return UUID.randomUUID().toString().also { attempt = it; _status.value = EmissionStatus.SENDING }
    }
    @Synchronized fun confirmed(ticket: String) {
        check(attempt == ticket && _status.value == EmissionStatus.SENDING)
        attempt = null
        // A confirmed document must still be shown if local latch cleanup fails.
        _status.value = try { store.release(); EmissionStatus.AVAILABLE } catch (_: Exception) { EmissionStatus.UNRESOLVED }
    }
    @Synchronized fun uncertain(ticket: String) {
        if (attempt == ticket) { attempt = null; _status.value = EmissionStatus.UNRESOLVED }
    }
}
