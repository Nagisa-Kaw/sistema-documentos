package org.sistemadocumentos.android.util

import java.io.File
import java.util.UUID

/** Session files and deliberately shared copies have separate lifetimes. */
class SessionPdfCache(cacheDirectory: File) {
    private val sessions = File(cacheDirectory, "official-pdf/sessions")
    private val shared = File(cacheDirectory, "shared-pdf")
    private val uuid = Regex("[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}")
    private fun directory(scope: String): File {
        require(uuid.matches(scope))
        return File(sessions, scope).also { require(it.canonicalFile.parentFile == sessions.canonicalFile) }
    }
    @Synchronized fun create(scope: String): File {
        val directory = directory(scope)
        check(directory.mkdirs() || directory.isDirectory)
        return File(directory, UUID.randomUUID().toString() + ".pdf")
    }
    @Synchronized fun clear(scope: String) {
        val directory = directory(scope)
        directory.listFiles()?.forEach { file ->
            require(file.canonicalFile.parentFile == directory.canonicalFile && file.isFile)
            check(file.delete() || !file.exists()) { "No se pudo retirar un PDF privado de la sesión." }
        }
        check(!directory.exists() || directory.delete()) { "No se pudo retirar la caché de la sesión." }
    }
    @Synchronized fun cleanupExcept(scope: String) {
        // Loose PDFs from older app versions might have outstanding share grants: never guess ownership.
        sessions.listFiles()?.filter { it.isDirectory && uuid.matches(it.name) && it.name != scope }?.forEach { clear(it.name) }
    }
    @Synchronized fun sharedCopy(scope: String, file: File): File {
        require(file.isFile && file.canonicalFile.parentFile == directory(scope).canonicalFile)
        check(shared.mkdirs() || shared.isDirectory)
        val copy = File(shared, UUID.randomUUID().toString() + ".pdf")
        try { file.copyTo(copy, overwrite = false); return copy }
        catch (e: Exception) { copy.delete(); throw e }
    }
}
