package org.sistemadocumentos.android

import android.os.Bundle
import android.view.WindowManager
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.runtime.*
import org.sistemadocumentos.android.ui.Appearance
import org.sistemadocumentos.android.ui.SistemaDocsTheme
import androidx.compose.material3.*
import androidx.compose.ui.graphics.luminance
import androidx.lifecycle.ViewModel
import androidx.lifecycle.ViewModelProvider
import androidx.lifecycle.viewmodel.compose.viewModel
import org.sistemadocumentos.android.ui.DocumentsApp
import org.sistemadocumentos.android.ui.DocumentsViewModel

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        // Release prevents sensitive document/session screenshots; debug permits controlled QA evidence.
        if (applicationInfo.flags and android.content.pm.ApplicationInfo.FLAG_DEBUGGABLE == 0)
            window.addFlags(WindowManager.LayoutParams.FLAG_SECURE)
        val container = (application as DocumentsApplication).container
        setContent {
            val preferences = remember { getSharedPreferences("appearance", MODE_PRIVATE) }
            var appearance by remember { mutableStateOf(runCatching { Appearance.valueOf(preferences.getString("theme", "SYSTEM")!!) }.getOrDefault(Appearance.SYSTEM)) }
            SistemaDocsTheme(appearance, { appearance = it; preferences.edit().putString("theme", it.name).apply() }) {
                val lightBars = MaterialTheme.colorScheme.background.luminance() > .5f
                SideEffect {
                    androidx.core.view.WindowCompat.getInsetsController(window, window.decorView).apply {
                        isAppearanceLightStatusBars = lightBars
                        isAppearanceLightNavigationBars = lightBars
                    }
                }
                val model: DocumentsViewModel = viewModel(factory = object : ViewModelProvider.Factory {
                    @Suppress("UNCHECKED_CAST")
                    override fun <T : ViewModel> create(modelClass: Class<T>): T = DocumentsViewModel(container) as T
                })
                DocumentsApp(model)
            }
        }
    }
    override fun onResume() { super.onResume(); (application as DocumentsApplication).container.pdf.cleanup() }
}
