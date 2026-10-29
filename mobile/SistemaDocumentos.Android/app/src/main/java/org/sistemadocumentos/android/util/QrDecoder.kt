package org.sistemadocumentos.android.util

import com.google.zxing.*
import com.google.zxing.common.HybridBinarizer

object QrDecoder {
    fun decodeLuma(bytes: ByteArray, width: Int, height: Int): String? {
        if (width <= 0 || height <= 0 || bytes.size.toLong() < width.toLong() * height) return null
        val reader = MultiFormatReader().apply { setHints(mapOf(DecodeHintType.POSSIBLE_FORMATS to listOf(BarcodeFormat.QR_CODE), DecodeHintType.TRY_HARDER to true)) }
        return try { reader.decodeWithState(BinaryBitmap(HybridBinarizer(PlanarYUVLuminanceSource(bytes, width, height, 0, 0, width, height, false)))).text }
        catch (_: NotFoundException) { null }
        catch (_: ReaderException) { null }
        finally { reader.reset() }
    }
}
