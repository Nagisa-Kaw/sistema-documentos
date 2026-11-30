package org.sistemadocumentos.android.di

import org.sistemadocumentos.android.data.repository.DocumentsRepository
import org.sistemadocumentos.android.util.PdfAccess

interface MobileContainer {
    val repository: DocumentsRepository
    val pdf: PdfAccess
    val apiUrl: String
    fun configure(url: String)
}
