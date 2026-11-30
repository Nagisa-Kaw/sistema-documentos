package org.sistemadocumentos.android

import androidx.test.core.app.ActivityScenario
import androidx.test.platform.app.InstrumentationRegistry
import androidx.test.uiautomator.*
import org.junit.Assert.*
import org.junit.Test
import java.io.File

/** Run directly after encrypted bootstrap, before any test configures a technical override. */
class Mobile2UiQaTest {
    @Test fun firstInstallUsesEmbeddedEndpointAndSupportsDarkAppearance() {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val device = UiDevice.getInstance(InstrumentationRegistry.getInstrumentation())
        val container = (context.applicationContext as DocumentsApplication).container
        assertTrue(BuildConfig.API_ORIGIN.isNotBlank())
        assertEquals(BuildConfig.API_ORIGIN, container.apiUrl)
        assertFalse(context.getSharedPreferences("public-settings", 0).contains("api-origin"))
        ActivityScenario.launch(MainActivity::class.java).use {
            assertTrue(device.wait(Until.hasObject(By.res("Correo")), 60_000))
            assertFalse(device.hasObject(By.text("URL HTTPS de la API")))
            device.takeScreenshot(File(context.noBackupFilesDir, "mobile2-first-install.png"))
            device.wait(Until.findObject(By.desc("Ajustes")), 15_000)!!.click()
            device.wait(Until.findObject(By.text("Oscuro")), 15_000)!!.click()
            device.waitForIdle()
            device.takeScreenshot(File(context.noBackupFilesDir, "mobile2-dark-settings.png"))
            assertFalse(device.hasObject(By.text("URL HTTPS de la API")))
            device.wait(Until.findObject(By.text("Según el sistema")), 15_000)!!.click()
        }
        assertFalse(context.getSharedPreferences("public-settings", 0).contains("api-origin"))
    }
}
