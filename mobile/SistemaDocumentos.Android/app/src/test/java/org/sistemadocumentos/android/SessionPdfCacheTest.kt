package org.sistemadocumentos.android

import org.junit.Assert.*
import org.junit.Rule
import org.junit.Test
import org.junit.rules.TemporaryFolder
import org.sistemadocumentos.android.data.security.*
import org.sistemadocumentos.android.util.SessionPdfCache
import java.io.File
import java.util.UUID

class SessionPdfCacheTest {
    @get:Rule val temporary = TemporaryFolder()
    @Test fun logoutRemovesOnlyItsPrivatePdfsAndPreservesSharedAndExternalCopies() {
        val boundary = SessionBoundary(); val cache = SessionPdfCache(temporary.root)
        boundary.subscribe { cache.clear(it.previous.scope) }
        val scope = boundary.snapshot().scope
        val privateFile = cache.create(scope).apply { writeText("%PDF-unit") }
        val shared = cache.sharedCopy(scope, privateFile)
        val external = temporary.newFile("user-saved.pdf").apply { writeText("saved-by-user") }
        val legacy = File(temporary.root, "official-pdf/legacy.pdf").apply { writeText("legacy share grant") }
        boundary.invalidate(SessionEnd.LOGOUT) { }
        assertFalse(privateFile.exists()); assertEquals("%PDF-unit", shared.readText())
        assertEquals("saved-by-user", external.readText()); assertEquals("legacy share grant", legacy.readText())
        cache.cleanupExcept(boundary.snapshot().scope); assertTrue(shared.exists()); assertTrue(legacy.exists())
    }
    @Test fun anOldSessionCannotShareOrDeleteAnotherSessionsFile() {
        val cache = SessionPdfCache(temporary.root)
        val first = UUID.randomUUID().toString(); val second = UUID.randomUUID().toString()
        val file = cache.create(second).apply { writeText("private-second") }
        assertThrows(IllegalArgumentException::class.java) { cache.sharedCopy(first, file) }
        cache.clear(first); assertEquals("private-second", file.readText())
        assertThrows(IllegalArgumentException::class.java) { cache.clear("../../outside") }
    }
    @Test fun staleSessionCannotPublishAfterInvalidationEvenIfAnotherCleanupFails() {
        val boundary = SessionBoundary(); val stamp = boundary.snapshot(); var reset = false
        boundary.subscribe { throw IllegalStateException("simulated file deletion failure") }
        boundary.subscribe { reset = true }
        assertThrows(IllegalStateException::class.java) { boundary.invalidate(SessionEnd.UNAUTHORIZED) { } }
        assertTrue(reset); assertFalse(boundary.isCurrent(stamp))
        assertThrows(SessionChanged::class.java) { boundary.current(stamp) { fail("stale mutation") } }
    }
}
