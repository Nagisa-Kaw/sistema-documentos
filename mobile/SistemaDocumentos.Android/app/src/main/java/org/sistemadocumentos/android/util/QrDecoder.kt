package org.sistemadocumentos.android.util

import com.google.zxing.*
import com.google.zxing.common.HybridBinarizer
import com.google.zxing.common.GlobalHistogramBinarizer

object QrDecoder {
    fun decodeLuma(bytes: ByteArray, width: Int, height: Int): String? {
        if (width <= 0 || height <= 0 || bytes.size.toLong() < width.toLong() * height) return null
        val reader = MultiFormatReader().apply { setHints(mapOf(DecodeHintType.POSSIBLE_FORMATS to listOf(BarcodeFormat.QR_CODE), DecodeHintType.TRY_HARDER to true)) }
        val source = PlanarYUVLuminanceSource(bytes, width, height, 0, 0, width, height, false)
        return try {
            // The full raster of a valid emitted PDF can fail the local threshold
            // while the same ZXing reader succeeds with a global threshold.
            // Keep the existing path first; one bounded fallback, no crop/URL change.
            for (binarizer in listOf(HybridBinarizer(source), GlobalHistogramBinarizer(source))) {
                try { return reader.decodeWithState(BinaryBitmap(binarizer)).text }
                catch (_: ReaderException) { reader.reset() }
            }
            null
        } finally { reader.reset() }
    }
}
