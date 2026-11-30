package org.sistemadocumentos.android

import org.junit.Test
import org.junit.Assert.*
import org.sistemadocumentos.android.ui.DocumentsViewModel
import org.sistemadocumentos.android.ui.MobileState
import org.sistemadocumentos.android.navigation.Destination
import org.sistemadocumentos.android.data.repository.ApiFailure
import java.io.IOException
import javax.net.ssl.SSLHandshakeException

class UiStateTest {
    @Test fun initialStateContainsNoDocumentAndNoEmission() {
        val initial = MobileState()
        assertNull(initial.document); assertNull(initial.pdf); assertNull(initial.preparation); assertFalse(initial.ready)
        assertEquals(Destination.HOME, initial.screen)
    }
    @Test fun networkErrorIsActionable() { assertTrue(DocumentsViewModel.userError(IOException("private-host-info")).startsWith("Sin conexión")) }
    @Test fun certificateErrorNeverSuggestsTlsBypass() { val message = DocumentsViewModel.userError(SSLHandshakeException("private-host-info")); assertTrue(message.contains("conexión segura")); assertTrue(message.contains("soporte")); assertFalse(message.contains("private-host-info")); assertFalse(message.contains("instalar certificados")) }
    @Test fun unknownFailureIsSanitized() { assertFalse(DocumentsViewModel.userError(IllegalStateException("secret-internal-path")).contains("secret")) }
    @Test fun permissionErrorHasNoStackTrace() { assertEquals("Permiso requerido", DocumentsViewModel.userError(ApiFailure(403, "Permiso requerido"))) }
    @Test fun pdfReturnsToDocumentBeforeSearch() {
        assertEquals(Destination.DETAIL, Destination.PDF.parent())
        assertEquals(Destination.DOCUMENTS, Destination.DETAIL.parent())
        assertEquals(Destination.HOME, Destination.DOCUMENTS.parent())
        assertNull(Destination.HOME.parent())
    }
    @Test fun childScreensKeepTheirParentMenuSelected() {
        assertEquals(Destination.DOCUMENTS, Destination.PDF.menuDestination())
        assertEquals(Destination.LOTS, Destination.LOT.menuDestination())
        assertEquals(Destination.SIGNERS, Destination.SIGNER.menuDestination())
    }
}
