package org.sistemadocumentos.android.data.security

import java.util.UUID

data class SessionStamp(val revision: Long, val scope: String)
enum class SessionEnd { UNAUTHORIZED, LOGOUT, SERVER_CHANGED, PASSWORD_CHANGED, REPLACED, CLEARED }
data class SessionInvalidation(val previous: SessionStamp, val current: SessionStamp, val reason: SessionEnd)
class SessionChanged : IllegalStateException("La sesión cambió. Vuelve a consultar con tu cuenta actual.")

/** One boundary for credentials, in-flight responses, private files and screen state. */
class SessionBoundary {
    private var stamp = SessionStamp(0, UUID.randomUUID().toString())
    private val listeners = linkedSetOf<(SessionInvalidation) -> Unit>()
    @Synchronized fun snapshot(): SessionStamp = stamp
    @Synchronized fun isCurrent(expected: SessionStamp): Boolean = expected == stamp
    @Synchronized fun <T> current(expected: SessionStamp, action: () -> T): T {
        if (expected != stamp) throw SessionChanged()
        return action()
    }
    @Synchronized fun publish(expected: SessionStamp, action: () -> Unit): Boolean {
        if (expected != stamp) return false
        action()
        return true
    }
    @Synchronized fun subscribe(listener: (SessionInvalidation) -> Unit): () -> Unit {
        listeners.add(listener)
        return { synchronized(this) { listeners.remove(listener); Unit } }
    }
    @Synchronized fun invalidate(reason: SessionEnd, clearCredentials: () -> Unit) {
        val old = stamp
        stamp = SessionStamp(old.revision + 1, UUID.randomUUID().toString())
        val event = SessionInvalidation(old, stamp, reason)
        var failure: Exception? = null
        try { clearCredentials() } catch (e: Exception) { failure = e }
        // A failed file deletion must not prevent the UI or other resources from being invalidated.
        listeners.toList().forEach { listener ->
            try { listener(event) } catch (e: Exception) { if (failure == null) failure = e }
        }
        failure?.let { throw it }
    }
}
