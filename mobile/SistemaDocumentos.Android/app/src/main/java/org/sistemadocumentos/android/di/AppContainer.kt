package org.sistemadocumentos.android.di

import android.content.Context
import org.sistemadocumentos.android.data.repository.DocumentsRepository
import org.sistemadocumentos.android.data.security.KeystoreSessionStore
import org.sistemadocumentos.android.data.security.EmissionSafety
import org.sistemadocumentos.android.data.security.KeystoreEmissionLockStore
import org.sistemadocumentos.android.util.InputSafety
import org.sistemadocumentos.android.util.PdfFiles
import org.sistemadocumentos.android.BuildConfig

class AppContainer(context: Context) : MobileContainer {
    private val settings = context.getSharedPreferences("public-settings", Context.MODE_PRIVATE)
    override val repository = DocumentsRepository(KeystoreSessionStore(context),
        emissionSafety = EmissionSafety(KeystoreEmissionLockStore(context)))
    override val pdf = PdfFiles(context, repository)
    override var apiUrl: String
        get() = EndpointConfiguration.resolve(BuildConfig.API_ORIGIN, BuildConfig.TECHNICAL_SETTINGS, settings.getString("api-origin", null))
        private set(value) { settings.edit().putString("api-origin", value).apply() }
    init { if (apiUrl.isNotBlank()) repository.configure(apiUrl); pdf.cleanup() }
    override fun configure(url: String) {
        check(BuildConfig.TECHNICAL_SETTINGS) { "El servidor institucional se configura al compilar la aplicación." }
        val checked = InputSafety.apiOrigin(url)
        repository.configure(checked); apiUrl = checked
    }
}
