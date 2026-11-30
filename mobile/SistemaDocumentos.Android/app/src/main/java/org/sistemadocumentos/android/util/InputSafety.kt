package org.sistemadocumentos.android.util

import java.net.URI

object InputSafety {
    fun apiOrigin(value: String): String {
        val u = runCatching { URI(value.trim()) }.getOrNull()
        require(u != null && u.scheme == "https" && !u.host.isNullOrBlank() && u.rawUserInfo == null &&
            u.rawQuery == null && u.rawFragment == null && u.rawPath in listOf("", "/") && (u.port == -1 || u.port in 1..65535)) {
            "Usa el origen HTTPS de la API, sin ruta, credenciales ni parámetros."
        }
        return u.toASCIIString().trimEnd('/') + "/"
    }
    fun qrToken(value: String, api: String): String {
        val u = runCatching { URI(value.trim()) }.getOrNull()
        val origin = URI(apiOrigin(api))
        require(u != null && u.scheme == "https" && u.host.equals(origin.host, true) && u.rawUserInfo == null &&
            u.rawQuery == null && u.rawFragment == null && (u.port == -1 || u.port in 1..65535)) { "El QR no pertenece al servidor configurado." }
        return requireNotNull(Regex("^/Validacion/Documento/([A-Za-z0-9_-]{20,128})$").matchEntire(u.rawPath)?.groupValues?.get(1)) {
            "Estructura de QR no admitida."
        }
    }
    fun code(value: String): String = value.trim().also {
        require(Regex("[A-Za-z0-9-]{6,100}").matches(it)) { "Código inválido." }
    }
}
