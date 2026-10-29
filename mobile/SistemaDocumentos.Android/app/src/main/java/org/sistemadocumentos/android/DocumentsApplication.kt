package org.sistemadocumentos.android
import android.app.Application
import org.sistemadocumentos.android.di.AppContainer
class DocumentsApplication : Application() {
    lateinit var container: AppContainer
        private set
    override fun onCreate() { super.onCreate(); container = AppContainer(this) }
}
