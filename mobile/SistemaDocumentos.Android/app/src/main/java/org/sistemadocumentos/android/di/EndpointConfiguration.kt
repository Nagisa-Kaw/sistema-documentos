package org.sistemadocumentos.android.di

/** A production install always uses its build origin, including after an upgrade from a technical build. */
object EndpointConfiguration {
    fun resolve(embedded: String, technicalSettings: Boolean, stored: String?): String =
        if (technicalSettings) stored ?: embedded else embedded
}
