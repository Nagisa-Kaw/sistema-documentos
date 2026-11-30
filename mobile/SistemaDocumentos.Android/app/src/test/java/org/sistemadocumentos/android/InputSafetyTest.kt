package org.sistemadocumentos.android

import com.google.gson.Gson
import com.google.zxing.BarcodeFormat
import com.google.zxing.qrcode.QRCodeWriter
import org.junit.Assert.*
import org.junit.Test
import org.sistemadocumentos.android.data.dto.*
import org.sistemadocumentos.android.ui.GenerationValues
import org.sistemadocumentos.android.util.*

class InputSafetyTest {
    private val origin = "https://qa.example:7643/"
    private val token = "a".repeat(43)
    @Test fun validHttpsOrigin() { assertEquals(origin, InputSafety.apiOrigin(" https://qa.example:7643 ")) }
    @Test fun rejectsUnsafeOrigins() {
        listOf("http://qa.example", "https://u:p@qa.example", "https://qa.example/file", "https://qa.example/?q=x", "https://qa.example/#x", "file:///test", "https://qa.example:70000").forEach { value -> assertThrows(IllegalArgumentException::class.java) { InputSafety.apiOrigin(value) } }
    }
    @Test fun acceptsOnlyCanonicalQr() { assertEquals(token, InputSafety.qrToken("https://qa.example:7644/Validacion/Documento/$token", origin)) }
    @Test fun rejectsExternalAndManipulatedQr() {
        listOf("https://evil.example/Validacion/Documento/$token", "http://qa.example/Validacion/Documento/$token", "https://qa.example/Validacion/Documento/$token?next=x", "https://qa.example/Validacion/Documento/$token#x", "https://qa.example/Validacion/Documento/short", "file:///etc/password", "javascript:alert(1)").forEach { value -> assertThrows(IllegalArgumentException::class.java) { InputSafety.qrToken(value, origin) } }
    }
    @Test fun manualCodeValidation() { assertEquals("ABC123-XYZ", InputSafety.code(" ABC123-XYZ ")); assertThrows(IllegalArgumentException::class.java) { InputSafety.code("../token") } }
    @Test fun roleMatrix() {
        fun p(role: String) = Profile("qa@example", listOf(role))
        assertTrue(p("Administrador").admin); assertTrue(p("Emisor").issue); assertTrue(p("Consulta").read)
        assertFalse(p("Consulta").issue); assertFalse(p("Diseñador").read); assertFalse(p("Emisor").admin)
    }
    @Test fun officialConfirmationContainsNoPdf() { assertEquals("{\"preparacionId\":\"qa-operation\"}", Gson().toJson(ConfirmRequest("qa-operation"))) }
    @Test fun typedVariablesAndAutomaticExclusion() {
        val vars = listOf(Variable("FOLIO", "Texto", null, true, null, true), Variable("EDAD", "Numero", null, true, null, false), Variable("FECHA_USUARIO", "Fecha", null, true, null, false))
        val parsed = GenerationValues.parse(vars, mapOf("FOLIO" to "manipulado", "EDAD" to "21", "FECHA_USUARIO" to "2026-10-07"))
        assertFalse(parsed.containsKey("FOLIO")); assertEquals("21", parsed["EDAD"].toString()); assertEquals("2026-10-07", parsed["FECHA_USUARIO"])
        assertThrows(IllegalArgumentException::class.java) { GenerationValues.parse(vars, mapOf("EDAD" to "NaN")) }
    }
    @Test fun qrDecoder() {
        val text = "https://qa.example:7644/Validacion/Documento/$token"
        val matrix = QRCodeWriter().encode(text, BarcodeFormat.QR_CODE, 512, 512)
        val luma = ByteArray(512 * 512) { i -> if (matrix[i % 512, i / 512]) 0 else 255.toByte() }
        assertEquals(text, QrDecoder.decodeLuma(luma, 512, 512)); assertNull(QrDecoder.decodeLuma(ByteArray(1), 512, 512))
    }
}
