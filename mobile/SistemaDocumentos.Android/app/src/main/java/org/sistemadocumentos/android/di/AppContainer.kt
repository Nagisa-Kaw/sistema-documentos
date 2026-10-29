package org.sistemadocumentos.android.di

import android.content.Context
import org.sistemadocumentos.android.data.repository.DocumentsRepository
import org.sistemadocumentos.android.data.security.KeystoreSessionStore
import org.sistemadocumentos.android.data.security.EmissionSafety
import org.sistemadocumentos.android.data.security.FileEmissionLockStore
import org.sistemadocumentos.android.util.InputSafety
import org.sistemadocumentos.android.util.PdfFiles
import java.io.File

class AppContainer(context: Context) : MobileContainer {
    private val settings = context.getSharedPreferences("public-settings", Context.MODE_PRIVATE)
    override val repository = DocumentsRepository(KeystoreSessionStore(context),
        emissionSafety = EmissionSafety(FileEmissionLockStore(File(context.noBackupFilesDir, "emission-unresolved.lock"))))
    override val pdf = PdfFiles(context, repository)
    override var apiUrl: String
        get() = settings.getString("api-origin", "") ?: ""
        private set(value) { settings.edit().putString("api-origin", value).apply() }
    init { if (apiUrl.isNotBlank()) repository.configure(apiUrl); pdf.cleanup() }
    override fun configure(url: String) {
        val checked = InputSafety.apiOrigin(url)
        repository.configure(checked); apiUrl = checked
    }
}
