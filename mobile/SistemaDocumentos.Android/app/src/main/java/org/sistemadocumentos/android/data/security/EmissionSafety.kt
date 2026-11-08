package org.sistemadocumentos.android.data.security

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.asStateFlow
import java.io.File
import java.io.FileOutputStream
import java.io.IOException
import java.util.UUID

data class PendingEmission(val preparationId: String, val origin: String, val owner: String, val attempts: Int = 1) {
    fun sameOperation(other: PendingEmission) = preparationId == other.preparationId && origin == other.origin && owner == other.owner
}

interface EmissionLockStore {
    fun locked(): Boolean
    fun acquire()
    fun release()
    fun pending(): PendingEmission? = null
    fun acquire(pending: PendingEmission) { acquire() }
    fun update(pending: PendingEmission) { error("This legacy lock cannot persist an identified retry.") }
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
    private var operation: PendingEmission? = null
    override fun locked() = value
    override fun acquire() { check(!value); value = true }
    override fun acquire(pending: PendingEmission) { acquire(); operation = pending }
    override fun pending() = operation
    override fun update(pending: PendingEmission) { check(value && operation?.sameOperation(pending) == true); operation = pending }
    override fun release() { value = false; operation = null }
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
    @Synchronized fun begin(pending: PendingEmission? = null): String {
        requireAvailable()
        try { if (pending == null) store.acquire() else store.acquire(pending) }
        catch (e: Exception) { _status.value = EmissionStatus.UNRESOLVED; throw e }
        return UUID.randomUUID().toString().also { attempt = it; _status.value = EmissionStatus.SENDING }
    }
    @Synchronized fun pendingFor(origin: String, owner: String): PendingEmission {
        check(_status.value != EmissionStatus.SENDING) { "La emisión todavía está en curso." }
        val pending = store.pending() ?: throw EmissionUnresolved()
        if (pending.origin != origin || pending.owner != owner) throw EmissionUnresolved()
        return pending
    }
    @Synchronized fun retry(expected: PendingEmission): String {
        check(_status.value == EmissionStatus.UNRESOLVED)
        val current = store.pending() ?: throw EmissionUnresolved()
        check(current.sameOperation(expected) && current.attempts in 1..2)
        store.update(current.copy(attempts = current.attempts + 1))
        return UUID.randomUUID().toString().also { attempt = it; _status.value = EmissionStatus.SENDING }
    }
    @Synchronized fun reconciled(expected: PendingEmission) {
        val current = store.pending() ?: throw EmissionUnresolved()
        check(current.sameOperation(expected))
        attempt = null
        _status.value = try { store.release(); EmissionStatus.AVAILABLE } catch (_: Exception) { EmissionStatus.UNRESOLVED }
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
