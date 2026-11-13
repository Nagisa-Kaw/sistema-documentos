package org.sistemadocumentos.android.data.dto

data class LoginRequest(val email: String, val password: String)
data class RefreshRequest(val refreshToken: String)
data class TokenResponse(val accessToken: String, val refreshToken: String, val expiresIn: Long)
data class Profile(val email: String, val roles: List<String>, val debeCambiarPassword: Boolean = false, val id: String? = null,
    val institucionId: Long? = null, val accesoGlobalInstitucional: Boolean? = null) {
    val admin get() = roles.contains("Administrador")
    // Missing metadata from an older API is unknown, never evidence of global authorization.
    val institutionalAccess get() = accesoGlobalInstitucional == null || institucionId != null || (admin && accesoGlobalInstitucional == true)
    val issue get() = institutionalAccess && (admin || roles.contains("Emisor"))
    val read get() = institutionalAccess && (issue || roles.contains("Consulta"))
    val institutionalScope get() = when {
        accesoGlobalInstitucional == null -> "La API no informa la asignación institucional."
        admin && accesoGlobalInstitucional == true -> "Acceso global institucional autorizado."
        institucionId != null -> "Institución asignada: $institucionId."
        else -> "Sin institución asignada: solicita la asignación a un administrador."
    }
}
data class Session(val origin: String, val access: String, val refresh: String, val expiresAt: Long)
data class Group(val etiqueta: String, val total: Int)
data class Activity(val fechaUtc: String, val accion: String, val modulo: String, val resultado: String)
data class Dashboard(val generados: Int, val constancias: Int?, val vigentes: Int, val vencidos: Int, val cancelados: Int, val revocados: Int,
    val documentosValidadosQr: Int, val intentosQr: Int, val validacionesQrExitosas: Int,
    val porTipo: List<Group>, val porCurso: List<Group>, val porEvento: List<Group>, val porAnio: List<Group>, val porFirmante: List<Group>, val actividad: List<Activity>, val ultimosDocumentos: List<SearchRow>)
data class SearchRow(val id: Long, val folio: String, val nombre: String?, val tipo: String, val institucion: String, val fechaUtc: String, val estado: String)
data class SearchPage(val elementos: List<SearchRow>, val total: Int, val pagina: Int, val tamano: Int)
data class DocumentData(val clave: String, val tipo: String, val valor: String?)
data class Document(val id: Long, val folio: String, val tipoDocumento: String, val plantilla: String, val versionPlantilla: Int,
    val propietario: String, val emitidoEn: String, val venceEl: String?, val estado: String, val codigoValidacion: String,
    val datos: List<DocumentData>?)
data class SignatureHistory(val marcador: String, val nombre: String, val cargo: String, val institucion: String, val versionFirma: Int)
data class Validation(val esValido: Boolean, val resultado: String, val folio: String?, val estado: String?, val tipoDocumento: String?, val institucion: String?, val emitidoEn: String?, val venceEl: String?)
data class Variable(val clave: String, val tipo: String, val descripcion: String?, val obligatoria: Boolean, val valorPredeterminado: String?, val automatica: Boolean)
data class Publication(val id: Long, val plantilla: String, val version: Int, val tipoDocumento: String, val variables: List<Variable>)
data class PrepareRequest(val publicacionPlantillaId: Long, val valores: Map<String, Any?>)
data class Preparation(val preparacionId: String)
data class ConfirmRequest(val preparacionId: String)
data class EmissionOperation(val preparacionId: String, val estado: String, val documentoId: Long?,
    val puedeReintentarMismaPreparacion: Boolean, val sinEmisionDefinitiva: Boolean)
data class LotRow(val fila: Int, val nombre: String, val estado: String, val error: String?, val documentoId: Long?, val folio: String?)
data class Lot(val id: String, val plantilla: String, val version: Int, val estado: String, val total: Int, val exitosas: Int, val fallidas: Int,
    val canceladas: Int, val pendientes: Int, val procesando: Int, val reintentables: Int, val porcentaje: Double, val pagina: Int, val paginas: Int, val filas: List<LotRow>)
data class Signature(val id: Long, val numero: Int, val tieneSello: Boolean)
data class Signer(val id: Long, val nombreCompleto: String, val cargo: String, val institucion: String, val activo: Boolean, val vigente: Boolean, val firmas: List<Signature>)
data class SignerState(val activo: Boolean)
data class PasswordRequest(val actual: String, val nueva: String, val confirmacion: String)
