package org.sistemadocumentos.android

import com.google.gson.Gson
import org.junit.Assert.*
import org.junit.Test
import org.sistemadocumentos.android.data.dto.Profile

class ProfileScopeTest {
    private fun profile(role: String, institution: Long?, global: Boolean?) = Profile("qa@example.invalid", listOf(role), institucionId = institution, accesoGlobalInstitucional = global)
    @Test fun explicitGlobalFlagRequiresAdministratorRole() {
        assertTrue(profile("Administrador", null, true).issue)
        assertFalse(profile("Emisor", null, true).issue)
        assertFalse(profile("Consulta", null, true).read)
    }
    @Test fun institutionAndRoleAreBothRequiredWhenScopeIsKnown() {
        assertTrue(profile("Consulta", 4, false).read)
        assertFalse(profile("Consulta", 4, false).issue)
        assertTrue(profile("Emisor", 4, false).issue)
        assertFalse(profile("Administrador", null, false).read)
        assertFalse(profile("Validador", 4, false).read)
    }
    @Test fun olderApiIsClearlyUnknownAndDoesNotInventGlobalAccess() {
        val p = Gson().fromJson("""{"email":"qa@example.invalid","roles":["Consulta"]}""", Profile::class.java)
        assertNull(p.accesoGlobalInstitucional)
        assertTrue(p.read)
        assertTrue(p.institutionalScope.contains("no informa"))
    }
    @Test fun actualApiFieldsAreDeserializedAndNoAssignmentDeniesPrivateMenus() {
        val p = Gson().fromJson("""{"email":"qa@example.invalid","roles":["Administrador"],"institucionId":null,"accesoGlobalInstitucional":false}""", Profile::class.java)
        assertFalse(p.read); assertFalse(p.issue)
        assertTrue(p.institutionalScope.startsWith("Sin institución"))
    }
}
