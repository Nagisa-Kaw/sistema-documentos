package org.sistemadocumentos.android.navigation

enum class Destination(val title: String) {
    HOME("Inicio"), DOCUMENTS("Documentos"), SCAN("Escanear / validar"), GENERATE("Generar"),
    LOTS("Lotes"), STATS("Estadísticas"), SIGNERS("Firmantes"), PROFILE("Perfil"), SETTINGS("Ajustes"),
    DETAIL("Detalle documental"), PDF("PDF oficial"), LOT("Detalle del lote"), SIGNER("Detalle del firmante");

    fun parent(): Destination? = when (this) {
        HOME -> null
        PDF -> DETAIL
        DETAIL -> DOCUMENTS
        LOT -> LOTS
        SIGNER -> SIGNERS
        else -> HOME
    }

    fun menuDestination(): Destination = when (this) {
        PDF, DETAIL -> DOCUMENTS
        LOT -> LOTS
        SIGNER -> SIGNERS
        else -> this
    }
}
