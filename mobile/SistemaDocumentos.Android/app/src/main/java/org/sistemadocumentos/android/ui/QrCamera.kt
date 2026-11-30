package org.sistemadocumentos.android.ui

import android.Manifest
import android.content.pm.PackageManager
import android.content.Intent
import android.net.Uri
import android.provider.Settings
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.camera.core.CameraSelector
import androidx.camera.core.ImageAnalysis
import androidx.camera.core.Preview
import androidx.camera.lifecycle.ProcessCameraProvider
import androidx.camera.view.PreviewView
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import androidx.compose.ui.viewinterop.AndroidView
import androidx.core.content.ContextCompat
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleEventObserver
import org.sistemadocumentos.android.util.QrDecoder
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicBoolean

@Composable
fun QrCamera(onResult: (String) -> Unit) {
    val context = LocalContext.current
    val lifecycle = LocalLifecycleOwner.current
    var allowed by remember { mutableStateOf(ContextCompat.checkSelfPermission(context, Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED) }
    var error by remember { mutableStateOf<String?>(null) }
    var denied by remember { mutableStateOf(false) }
    val permission = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) { allowed = it; denied = !it }
    DisposableEffect(lifecycle) {
        val observer = LifecycleEventObserver { _, event ->
            if (event == Lifecycle.Event.ON_RESUME) allowed = ContextCompat.checkSelfPermission(context, Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED
        }
        lifecycle.lifecycle.addObserver(observer)
        onDispose { lifecycle.lifecycle.removeObserver(observer) }
    }
    if (!allowed) {
        Text("La cámara se utiliza únicamente para leer el QR. También puedes pegar el código o URL.")
        Button(onClick = { permission.launch(Manifest.permission.CAMERA) }) { Text("Permitir cámara") }
        if (denied) TextButton(onClick = { context.startActivity(Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.parse("package:${context.packageName}"))) }) { Text("Abrir permisos de cámara") }
        return
    }
    val previewView = remember { PreviewView(context) }
    val callback by rememberUpdatedState(onResult)
    val executor = remember { Executors.newSingleThreadExecutor() }
    val delivered = remember { AtomicBoolean(false) }
    DisposableEffect(lifecycle, previewView) {
        var provider: ProcessCameraProvider? = null
        val cancelled = AtomicBoolean(false)
        val future = ProcessCameraProvider.getInstance(context)
        future.addListener({
            if (!cancelled.get()) try {
                provider = future.get()
                val preview = Preview.Builder().build().also { it.surfaceProvider = previewView.surfaceProvider }
                val analysis = ImageAnalysis.Builder().setBackpressureStrategy(ImageAnalysis.STRATEGY_KEEP_ONLY_LATEST).build()
                var previous = 0L
                analysis.setAnalyzer(executor) { image ->
                    try {
                        val now = System.currentTimeMillis()
                        if (!delivered.get() && now - previous > 300) {
                            previous = now
                            val plane = image.planes[0]
                            val buffer = plane.buffer.duplicate()
                            val crop = image.cropRect
                            val width = crop.width(); val height = crop.height()
                            val luma = ByteArray(width * height)
                            for (y in 0 until height) for (x in 0 until width)
                                luma[y * width + x] = buffer.get((y + crop.top) * plane.rowStride + (x + crop.left) * plane.pixelStride)
                            QrDecoder.decodeLuma(luma, width, height)?.let { text ->
                                if (delivered.compareAndSet(false, true)) ContextCompat.getMainExecutor(context).execute { if (!cancelled.get()) callback(text) }
                            }
                        }
                    } catch (_: Exception) {
                        // Unsupported/corrupt frames must not terminate the analysis thread.
                        ContextCompat.getMainExecutor(context).execute {
                            if (!cancelled.get()) error = "No se pudo leer este cuadro. Puedes usar el código manual."
                        }
                    } finally { image.close() }
                }
                provider?.bindToLifecycle(lifecycle, CameraSelector.DEFAULT_BACK_CAMERA, preview, analysis)
            } catch (_: Exception) { error = "Cámara no disponible. Usa el código o pega la URL del QR." }
        }, ContextCompat.getMainExecutor(context))
        onDispose { cancelled.set(true); provider?.unbindAll(); executor.shutdown() }
    }
    AndroidView(factory = { previewView }, modifier = Modifier.fillMaxWidth().height(260.dp))
    error?.let { Text(it) }
}
