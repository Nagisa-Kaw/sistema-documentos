package org.sistemadocumentos.android.util

import android.content.Intent
import android.net.Uri
import java.io.File

interface PdfAccess {
    suspend fun download(id: Long): File
    fun share(file: File): Intent
    suspend fun export(file: File, uri: Uri) { error("Exportación no disponible.") }
    fun cleanup()
}
