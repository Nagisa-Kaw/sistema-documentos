package org.sistemadocumentos.android.ui

import org.sistemadocumentos.android.data.dto.Variable
import java.time.LocalDate

object GenerationValues {
    fun parse(variables: List<Variable>, values: Map<String, String>): Map<String, Any?> = variables.filter { !it.automatica }.associate { variable ->
        val raw = values[variable.clave]?.trim().orEmpty()
        require(!variable.obligatoria || raw.isNotEmpty()) { "Completa ${variable.clave}." }
        require(raw.length <= 4000) { "${variable.clave}: valor demasiado largo." }
        val value: Any? = if (raw.isEmpty()) null else when (variable.tipo.lowercase()) {
            "numero", "número" -> raw.toBigDecimalOrNull() ?: throw IllegalArgumentException("${variable.clave}: número inválido.")
            "fecha" -> try { LocalDate.parse(raw).toString() } catch (_: Exception) { throw IllegalArgumentException("${variable.clave}: usa fecha AAAA-MM-DD.") }
            "booleano" -> when (raw.lowercase()) { "true", "sí", "si" -> true; "false", "no" -> false; else -> throw IllegalArgumentException("${variable.clave}: utiliza true o false.") }
            else -> raw
        }
        variable.clave to value
    }
}
