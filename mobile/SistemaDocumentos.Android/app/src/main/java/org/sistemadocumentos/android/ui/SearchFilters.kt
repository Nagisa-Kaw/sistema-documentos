package org.sistemadocumentos.android.ui

import java.time.LocalDate
import java.util.UUID

object SearchFilters {
    // Names match DocumentoBusquedaFiltro; values are encoded by Retrofit QueryMap.
    fun normalize(values: Map<String, String>): Map<String, String> {
        val result = values.mapValues { it.value.trim() }.filterValues { it.isNotEmpty() }
        result["fecha"]?.let { raw ->
            require(runCatching { LocalDate.parse(raw).toString() == raw }.getOrDefault(false)) { "Fecha: usa AAAA-MM-DD y una fecha válida." }
        }
        result["lote"]?.let { raw ->
            require(runCatching { UUID.fromString(raw).toString().equals(raw, true) }.getOrDefault(false)) { "Lote: utiliza su identificador UUID completo." }
        }
        return result
    }
}
