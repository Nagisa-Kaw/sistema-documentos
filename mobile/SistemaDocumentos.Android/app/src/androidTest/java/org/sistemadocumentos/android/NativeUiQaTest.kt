package org.sistemadocumentos.android

import androidx.test.core.app.ActivityScenario
import androidx.test.platform.app.InstrumentationRegistry
import androidx.test.uiautomator.*
import kotlinx.coroutines.runBlocking
import org.junit.Test
import org.junit.Rule
import org.junit.rules.TestWatcher
import org.junit.runner.Description
import org.junit.Assert.*
import java.io.File

/** Native accessibility instrumentation: avoids Espresso 3.7's removed InputManager API on Android17. */
class NativeUiQaTest {
    private val context get() = InstrumentationRegistry.getInstrumentation().targetContext
    private val container get() = (context.applicationContext as DocumentsApplication).container
    private val device get() = UiDevice.getInstance(InstrumentationRegistry.getInstrumentation())
    @get:Rule val diagnostics = object : TestWatcher() {
        override fun failed(e: Throwable?, description: Description) {
            device.takeScreenshot(File(context.noBackupFilesDir, "qa-failure-${description.methodName}.png"))
            device.dumpWindowHierarchy(File(context.noBackupFilesDir, "qa-failure-${description.methodName}.xml"))
        }
    }
    private fun visible(text: String): UiObject2 {
        val deadline = android.os.SystemClock.uptimeMillis() + 120_000
        var direction = Direction.DOWN
        do {
            // Only wait for these identified AVD system components. Never dismiss our app's failure.
            if (listOf("System UI isn't responding", "Pixel Launcher isn't responding").any { device.hasObject(By.text(it)) }) {
                android.util.Log.w("SistemaDocsQaUi", "Waiting for an identified emulator system component to recover")
                device.findObject(By.text("Wait"))?.click()
            }
            device.wait(Until.findObject(By.textContains(text)), 1_000)?.let {
                try {
                    if (it.visibleBounds.width() > 0 && it.visibleBounds.height() > 0) return it
                } catch (_: StaleObjectException) { /* Compose replaced this node; fetch a fresh one. */ }
            }
            device.findObject(By.scrollable(true))?.let { scroller ->
                if (!scroller.scroll(direction, .6f)) direction = if (direction == Direction.DOWN) Direction.UP else Direction.DOWN
            }
        } while (android.os.SystemClock.uptimeMillis() < deadline)
        device.takeScreenshot(File(context.noBackupFilesDir, "qa-timeout-${text.hashCode()}.png"))
        device.dumpWindowHierarchy(File(context.noBackupFilesDir, "qa-timeout-${text.hashCode()}.xml"))
        error("Expected UI state did not appear: $text")
    }
    private fun click(text: String) {
        visible(text)
        val deadline = android.os.SystemClock.uptimeMillis() + 30_000
        var direction = Direction.DOWN
        do {
            val automation = InstrumentationRegistry.getInstrumentation().uiAutomation
            val root = automation.rootInActiveWindow
            val nodes = java.util.ArrayDeque<android.view.accessibility.AccessibilityNodeInfo>()
            if (root != null) nodes.add(root)
            var action: android.view.accessibility.AccessibilityNodeInfo? = null
            var visited = 0
            while (nodes.isNotEmpty() && visited++ < 2_000) {
                val node = nodes.removeFirst()
                if (node.packageName?.toString() == context.packageName && node.text?.toString() == text) {
                    action = node; break
                }
                for (i in 0 until node.childCount) node.getChild(i)?.let { nodes.add(it) }
            }
            while (action != null && !action.isClickable) action = action.parent
            if (action?.isEnabled == true && action.performAction(android.view.accessibility.AccessibilityNodeInfo.ACTION_CLICK)) {
                device.waitForIdle(); return
            }
            device.findObject(By.scrollable(true))?.let { scroller ->
                if (!scroller.scroll(direction, .5f)) direction = if (direction == Direction.DOWN) Direction.UP else Direction.DOWN
            }
            device.wait(Until.hasObject(By.text(text)), 250)
        } while (android.os.SystemClock.uptimeMillis() < deadline)
        device.takeScreenshot(File(context.noBackupFilesDir, "qa-action-timeout-${text.hashCode()}.png"))
        device.dumpWindowHierarchy(File(context.noBackupFilesDir, "qa-action-timeout-${text.hashCode()}.xml"))
        error("No enabled accessibility action accepted: $text")
    }
    private fun field(label: String, value: String) {
        visible(label)
        val node = device.wait(Until.findObject(By.res(label)), 10_000)
        requireNotNull(node) { "Expected input unavailable." }.click()
        // Focus lets Compose bring a partially visible field above the IME at large font sizes.
        device.waitForIdle()
        requireNotNull(device.wait(Until.findObject(By.res(label)), 10_000)).text = value
        InstrumentationRegistry.getInstrumentation().runOnMainSync {
            androidx.test.runner.lifecycle.ActivityLifecycleMonitorRegistry.getInstance()
                .getActivitiesInStage(androidx.test.runner.lifecycle.Stage.RESUMED).forEach {
                    it.currentFocus?.clearFocus()
                    it.window.insetsController?.hide(android.view.WindowInsets.Type.ime())
                }
        }
        device.waitForIdle()
    }
    private fun menu(label: String) {
        click("Menú"); visible("Sistema Documentos"); click(label)
        check(device.wait(Until.gone(By.text("Sistema Documentos")), 30_000)) { "Navigation drawer did not close after selecting $label" }
    }
    @Test fun pdfSaveZoomAndCameraDenialRecovery() {
        val qa = QaFixture.read(); container.configure(qa.api)
        runBlocking { container.repository.login(qa.admin.email, qa.admin.password) }
        ActivityScenario.launch(MainActivity::class.java).use {
            visible("Resumen del servidor")
            menu("Documentos"); visible("Buscar")
            val doc = runBlocking { container.repository.document(qa.documentId) }
            field("Folio", doc.folio); click("Buscar"); visible(doc.folio)
            click("Abrir documento"); click("Ver / descargar PDF"); visible("Compartir PDF")
            click("Ampliar"); visible("150%")
            click("Reducir"); visible("100%")
            click("Guardar PDF")
            val save = device.wait(Until.findObject(By.res("com.google.android.documentsui", "action_menu_save")), 15_000)
                ?: device.wait(Until.findObject(By.res("com.android.documentsui", "action_menu_save")), 5_000)
                ?: device.wait(Until.findObject(By.text("SAVE")), 5_000)
                ?: device.wait(Until.findObject(By.text("Save")), 5_000)
            assertNotNull("System document picker save action", save)
            save!!.click(); visible("PDF guardado en la ubicación elegida.")
            menu("Perfil"); visible("Acceso global institucional autorizado.")
            menu("Escanear / validar"); visible("Código de validación")
            device.executeShellCommand("pm revoke org.sistemadocumentos.android android.permission.CAMERA")
            click("Escanear QR"); visible("Permitir cámara"); click("Permitir cámara")
            val deny = device.wait(Until.findObject(By.res("com.google.android.permissioncontroller", "permission_deny_button")), 10_000)
                ?: device.wait(Until.findObject(By.res("com.android.permissioncontroller", "permission_deny_button")), 5_000)
                ?: device.wait(Until.findObject(By.text("Don’t allow")), 5_000)
            assertNotNull("Camera runtime permission dialog", deny)
            deny!!.click(); visible("Abrir permisos de cámara")
            click("Cerrar cámara")
            field("Código de validación", doc.codigoValidacion); click("Consultar"); visible("Documento válido")
            device.takeScreenshot(File(context.noBackupFilesDir, "qa-mobile-completion.png"))
        }
    }
    @Test fun loginNavigationSearchPdfValidationAndResponsive() {
        val qa = QaFixture.read(); container.repository.clearSession()
        ActivityScenario.launch(MainActivity::class.java).use { scenario ->
            // Slow software-GPU AVDs can display a System UI ANR (not our application's ANR).
            // Do not suppress/close an app crash or permission dialog; allow the system to recover.
            if (device.hasObject(By.text("System UI isn't responding"))) device.findObject(By.text("Wait"))?.click()
            visible("Conexión segura"); field("URL HTTPS de la API", qa.api); click("Guardar servidor")
            visible("Servidor HTTPS configurado."); click("Entendido")
            field("Correo", qa.admin.email); field("Contraseña", qa.admin.password)
            click("Entrar"); visible("Resumen del servidor")
            assertTrue(container.repository.profile.value!!.admin)
            device.takeScreenshot(File(context.noBackupFilesDir, "qa-dashboard.png"))
            menu("Documentos"); visible("Buscar")
            field("Nombre", "QA"); click("Buscar"); visible("resultados")
            click("Más filtros"); visible("Curso"); click("Ocultar filtros")
            val doc = runBlocking { container.repository.document(qa.documentId) }
            field("Folio", doc.folio); click("Buscar"); visible(doc.folio)
            click("Abrir documento"); visible("Firmas aplicadas")
            click("Ver / descargar PDF"); visible("Compartir PDF")
            device.takeScreenshot(File(context.noBackupFilesDir, "qa-pdf.png"))
            click("Compartir PDF")
            // Wait for the real Android chooser before Back; otherwise Back can hit our own app.
            assertTrue("Android share chooser did not open", device.wait(Until.hasObject(By.pkg("com.android.intentresolver")), 30_000))
            device.pressBack(); visible("Compartir PDF")
            device.pressBack(); visible("Firmas aplicadas")
            click("Ver / descargar PDF"); visible("Compartir PDF")
            menu("Escanear / validar"); visible("Código de validación")
            field("Código de validación", doc.codigoValidacion); click("Consultar"); visible("Documento válido")
            menu("Lotes"); visible("Consultar lote"); click("Consultar lote"); visible("El servidor procesa el lote")
            menu("Estadísticas"); visible("Por tipo")
            menu("Firmantes"); visible("Detalle del firmante"); click("Detalle del firmante"); visible("Firma / sello privados")
            menu("Generar"); visible("Android no calcula folio")
            menu("Inicio"); visible("Resumen del servidor")
            scenario.onActivity { it.requestedOrientation = android.content.pm.ActivityInfo.SCREEN_ORIENTATION_LANDSCAPE }
            device.waitForIdle(); visible("Menú")
            device.takeScreenshot(File(context.noBackupFilesDir, "qa-landscape.png"))
            scenario.onActivity { it.requestedOrientation = android.content.pm.ActivityInfo.SCREEN_ORIENTATION_PORTRAIT }
            device.waitForIdle(); visible("Menú")
            scenario.recreate(); visible("Menú")
            assertTrue(container.repository.profile.value!!.admin)
            // No destination selected in share sheet; no document transmitted to a third party.
        }
    }
    @Test fun consultaPublicValidationConnectionRecoveryAndLargeText() {
        val qa = QaFixture.read(); container.repository.clearSession(); container.configure(qa.api)
        val previousScale = device.executeShellCommand("settings get system font_scale").trim().toFloatOrNull() ?: 1f
        try {
            // AVD-only accessibility setting; restore the exact prior value even if an assertion fails.
            device.executeShellCommand("settings put system font_scale 1.3")
            ActivityScenario.launch(MainActivity::class.java).use {
                visible("Conexión segura")
                field("URL HTTPS de la API", "https://localhost:17643"); click("Guardar servidor"); click("Entendido")
                field("Correo", qa.consulta.email); field("Contraseña", qa.consulta.password); click("Entrar")
                visible("Sin conexión"); click("Entendido")
                field("URL HTTPS de la API", qa.api); click("Guardar servidor"); click("Entendido")
                field("Correo", qa.consulta.email); field("Contraseña", qa.consulta.password); click("Entrar")
                visible("Resumen del servidor")
                click("Menú"); visible("Perfil")
                assertFalse(device.hasObject(By.text("Generar")))
                assertFalse(device.hasObject(By.text("Firmantes")))
                device.takeScreenshot(File(context.noBackupFilesDir, "qa-large-text-menu.png"))
                click("Escanear / validar"); visible("Código de validación")
                field("Código de validación", requireNotNull(qa.code)); click("Consultar"); visible("Documento válido")
                runBlocking { assertTrue(container.repository.logout()) }
                menu("Escanear / validar")
                visible("Sin sesión se admiten código")
                field("Código de validación", requireNotNull(qa.code)); click("Consultar"); visible("Documento válido")
                field("Código de validación", "NOEXISTE1234"); click("Consultar"); visible("Documento no válido")
                assertNull(container.repository.profile.value)
                device.takeScreenshot(File(context.noBackupFilesDir, "qa-public-validation.png"))
            }
        } finally {
            container.configure(qa.api)
            device.executeShellCommand("settings put system font_scale $previousScale")
        }
    }
}
