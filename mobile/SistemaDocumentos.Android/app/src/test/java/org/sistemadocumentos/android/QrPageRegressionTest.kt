package org.sistemadocumentos.android

import com.google.zxing.BarcodeFormat
import com.google.zxing.EncodeHintType
import com.google.zxing.qrcode.QRCodeWriter
import com.google.zxing.qrcode.decoder.ErrorCorrectionLevel
import org.junit.Assert.*
import org.junit.Test
import org.sistemadocumentos.android.util.QrDecoder

class QrPageRegressionTest {
    @Test fun readsSmallSyntheticQrAcrossFullDocumentPositions() {
        val width=1836;val height=2376
        val expected="https://qa.example.invalid/Validacion/Documento/"+"0123456789abcdef".repeat(4)
        val matrix=QRCodeWriter().encode(expected,BarcodeFormat.QR_CODE,360,360,
            mapOf(EncodeHintType.ERROR_CORRECTION to ErrorCorrectionLevel.M,EncodeHintType.MARGIN to 4))
        for((left,top) in listOf(120 to 120,1320 to 120,120 to 1770,1320 to 1770)) {
            val luma=ByteArray(width*height){255.toByte()}
            for(y in 0 until 360)for(x in 0 until 360)luma[(top+y)*width+left+x]=if(matrix[x,y])0 else 255.toByte()
            assertEquals("Document position $left,$top",expected,QrDecoder.decodeLuma(luma,width,height))
        }
    }
    @Test fun blankAndTruncatedFramesNeverInventQrContent() {
        assertNull(QrDecoder.decodeLuma(ByteArray(1200*1600){255.toByte()},1200,1600))
        assertNull(QrDecoder.decodeLuma(ByteArray(1200*1600),1200,1600))
        assertNull(QrDecoder.decodeLuma(ByteArray(32),1200,1600))
        assertNull(QrDecoder.decodeLuma(ByteArray(32),Int.MAX_VALUE,Int.MAX_VALUE))
    }
}
