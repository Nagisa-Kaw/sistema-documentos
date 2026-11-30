package org.sistemadocumentos.android

import org.junit.Assert.*
import org.junit.Test
import org.sistemadocumentos.android.ui.SearchFilters
import org.sistemadocumentos.android.qa.QaIsolationGate

class SearchFiltersTest {
    @Test fun validLeapDateAndRealFilterNamesArePreserved() {
        val result = SearchFilters.normalize(mapOf("firmante" to "  Ana Pérez ", "lote" to "12345678-1234-1234-1234-123456789abc", "fecha" to "2024-02-29", "nombre" to " "))
        assertEquals("Ana Pérez", result["firmante"]); assertEquals("2024-02-29", result["fecha"]); assertFalse(result.containsKey("nombre"))
    }
    @Test fun rejectsInvalidDatesAndIncompleteLotIdsBeforeHttp() {
        listOf("2026-02-29", "15/10/2026", "2026-10-15T00:00:00").forEach { date ->
            assertThrows(IllegalArgumentException::class.java) { SearchFilters.normalize(mapOf("fecha" to date)) }
        }
        listOf("1", "1-1-1-1-1", "../../path").forEach { lot ->
            assertThrows(IllegalArgumentException::class.java) { SearchFilters.normalize(mapOf("lote" to lot)) }
        }
    }
    @Test fun noFixtureNameOrRunnerFlagCanAuthorizeAnUnverifiedBackend() {
        // Deliberate universal deny until the server/DB/storage attestation is reviewed in a later phase.
        val failure = assertThrows(SecurityException::class.java) { QaIsolationGate.requireApprovedBackend() }
        assertTrue(failure.message!!.contains("sistema_documentos_clean_20261014_01a13d35"))
    }
}
