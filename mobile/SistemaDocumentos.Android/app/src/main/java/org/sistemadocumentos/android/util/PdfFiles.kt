package org.sistemadocumentos.android.util

import android.content.ClipData
import android.content.Context
import android.content.Intent
import android.net.Uri
import androidx.core.content.FileProvider
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import org.sistemadocumentos.android.data.repository.DocumentsRepository
import org.sistemadocumentos.android.data.security.SessionChanged
import java.io.File
import java.io.DataInputStream

class PdfFiles(private val context: Context, private val repository: DocumentsRepository) : PdfAccess {
    private val cache = SessionPdfCache(context.cacheDir)
    init { repository.boundary.subscribe { cache.clear(it.previous.scope) } }
    override fun cleanup() { cache.cleanupExcept(repository.boundary.snapshot().scope) }
    override suspend fun download(id: Long): File = withContext(Dispatchers.IO) {
        val stamp = repository.boundary.snapshot()
        val target = repository.boundary.current(stamp) { cache.create(stamp.scope) }
        try {
            repository.pdf(id).use { body ->
                require(body.contentType()?.type == "application" && body.contentType()?.subtype == "pdf") { "Respuesta PDF inválida." }
                body.byteStream().buffered().use { input ->
                    val header = ByteArray(5)
                    DataInputStream(input).readFully(header)
                    require(String(header, Charsets.US_ASCII) == "%PDF-") { "El archivo no es un PDF válido." }
                    target.outputStream().use { output ->
                        output.write(header)
                        val buffer = ByteArray(65536); var total = 5L
                        while (true) {
                            val count = input.read(buffer); if (count < 0) break
                            total += count; require(total <= 32 * 1024 * 1024) { "PDF demasiado grande para la caché móvil (32 MB)." }
                            output.write(buffer, 0, count)
                        }
                    }
                    require(target.length() > 100) { "PDF incompleto." }
                }
            }
            if (!repository.boundary.isCurrent(stamp)) throw SessionChanged()
            target
        } catch (e: Exception) { target.delete(); throw e }
    }
    override fun share(file: File): Intent {
        val stamp = repository.boundary.snapshot()
        val shared = repository.boundary.current(stamp) {
            check(repository.profile.value != null) { "Inicia sesión nuevamente para compartir." }
            cache.sharedCopy(stamp.scope, file)
        }
        // Only this deliberate copy gets a URI grant. Session invalidation never deletes it.
        val uri = FileProvider.getUriForFile(context, context.packageName + ".files", shared)
        return Intent.createChooser(Intent(Intent.ACTION_SEND).apply {
            type = "application/pdf"; putExtra(Intent.EXTRA_STREAM, uri)
            clipData = ClipData.newUri(context.contentResolver, "PDF oficial", uri)
            addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
        }, "Compartir PDF oficial")
    }
    override suspend fun export(file: File, uri: Uri) = withContext(Dispatchers.IO) {
        require(uri.scheme == "content") { "Destino de archivo no admitido." }
        val stamp = repository.boundary.snapshot()
        // Authorize the private source again after returning from the system picker.
        val input = repository.boundary.current(stamp) {
            check(repository.profile.value != null) { "Inicia sesión nuevamente para guardar." }
            cache.sharedCopy(stamp.scope, file)
        }
        try {
            input.inputStream().use { source ->
                requireNotNull(context.contentResolver.openOutputStream(uri, "w")) { "No se pudo abrir el destino." }.use { target ->
                    source.copyTo(target)
                }
            }
        } finally { input.delete() }
        Unit
    }
}
