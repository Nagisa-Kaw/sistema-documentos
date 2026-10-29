package org.sistemadocumentos.android.util

import android.content.Intent
import java.io.File

interface PdfAccess {
    suspend fun download(id: Long): File
    fun share(file: File): Intent
    fun cleanup()
}
