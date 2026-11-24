package org.sistemadocumentos.android.ui

import android.graphics.Bitmap
import android.graphics.pdf.PdfRenderer
import android.os.ParcelFileDescriptor
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.verticalScroll
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlinx.coroutines.launch
import org.sistemadocumentos.android.util.PdfAccess
import java.io.File

@Composable
fun PdfScreen(file: File, files: PdfAccess) {
    val context = LocalContext.current
    var page by remember(file) { mutableIntStateOf(0) }
    var count by remember(file) { mutableIntStateOf(0) }
    var bitmap by remember(file) { mutableStateOf<Bitmap?>(null) }
    var error by remember(file) { mutableStateOf<String?>(null) }
    var working by remember(file) { mutableStateOf(false) }
    var retry by remember(file) { mutableIntStateOf(0) }
    var zoom by remember(file) { mutableFloatStateOf(1f) }
    var saved by remember(file) { mutableStateOf(false) }
    var exporting by remember(file) { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    val save = rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("application/pdf")) { uri ->
        if (uri != null) scope.launch {
            exporting = true; saved = false
            try { files.export(file, uri); saved = true }
            catch (e: kotlinx.coroutines.CancellationException) { throw e }
            catch (_: Exception) { error = "No se pudo guardar el PDF. Revisa la sesión y el espacio del destino; puede haber quedado un archivo incompleto." }
            finally { exporting = false }
        }
    }
    // Each page is isolated and closed after rasterization; no collection of all page bitmaps.
    LaunchedEffect(file, page, retry) {
        working = true; error = null
        try {
            val result = withContext(Dispatchers.IO) {
                PdfRenderer(ParcelFileDescriptor.open(file, ParcelFileDescriptor.MODE_READ_ONLY)).use { renderer ->
                    require(renderer.pageCount > 0)
                    renderer.openPage(page.coerceIn(0, renderer.pageCount - 1)).use { pdfPage ->
                        val scale = minOf(2f, 1600f / maxOf(pdfPage.width, pdfPage.height))
                        val image = Bitmap.createBitmap((pdfPage.width * scale).toInt().coerceAtLeast(1), (pdfPage.height * scale).toInt().coerceAtLeast(1), Bitmap.Config.ARGB_8888)
                        try {
                            image.eraseColor(android.graphics.Color.WHITE)
                            pdfPage.render(image, null, null, PdfRenderer.Page.RENDER_MODE_FOR_DISPLAY)
                            renderer.pageCount to image
                        } catch (e: Exception) { image.recycle(); throw e }
                    }
                }
            }
            // Compose/RenderThread may still draw the previous bitmap. Let GC release it safely.
            count = result.first; bitmap = result.second
        } catch (e: kotlinx.coroutines.CancellationException) { throw e }
        catch (_: Exception) { error = "No se pudo visualizar el PDF. Vuelve a descargar el archivo autorizado." }
        finally { working = false }
    }
    Column(Modifier.fillMaxSize().padding(12.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Surface(shape = MaterialTheme.shapes.medium, color = MaterialTheme.colorScheme.primaryContainer) {
            Row(Modifier.fillMaxWidth().padding(16.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                Icon(DocsIcons.Document, null)
                Text(if (count > 0) "PDF oficial · página ${page + 1} de $count" else "Abriendo PDF oficial…", style = MaterialTheme.typography.titleSmall)
            }
        }
        if (working) LinearProgressIndicator(Modifier.fillMaxWidth())
        error?.let { Text(it); TextButton(onClick = { retry++ }, enabled = !working) { Text("Reintentar visualización") } }
        bitmap?.let { image -> BoxWithConstraints(Modifier.weight(1f).fillMaxWidth()) {
            val width = maxWidth
            Box(Modifier.fillMaxSize().horizontalScroll(rememberScrollState()).verticalScroll(rememberScrollState())) {
                Image(image.asImageBitmap(), "Página ${page + 1} del PDF oficial", modifier = Modifier.width(width * zoom).aspectRatio(image.width.toFloat() / image.height).background(Color.White))
            }
        } }
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
            TextButton(enabled = !working && page > 0, onClick = { page-- }) { Text("Anterior") }
            TextButton(enabled = !working && page + 1 < count, onClick = { page++ }) { Text("Siguiente") }
        }
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
            TextButton(enabled = zoom > 1f, onClick = { zoom = (zoom - .5f).coerceAtLeast(1f) }) { Text("Reducir") }
            Text("${(zoom * 100).toInt()}%")
            TextButton(enabled = zoom < 3f, onClick = { zoom += .5f }) { Text("Ampliar") }
        }
        Button(enabled = !working && !exporting && count > 0, onClick = { save.launch("Documento.pdf") }, modifier = Modifier.fillMaxWidth()) { Text(if (exporting) "Guardando PDF…" else "Guardar PDF") }
        if (saved) Text("PDF guardado en la ubicación elegida.")
        Button(enabled = !working && !exporting && count > 0, onClick = { runCatching { context.startActivity(files.share(file)) }.onFailure { error = "No se pudo compartir. Revisa la sesión y las aplicaciones disponibles." } }, modifier = Modifier.fillMaxWidth()) { Text("Compartir PDF") }
        Text("Elige dónde guardar o con quién compartir. Las copias exportadas permanecen fuera de la caché privada al cerrar sesión.", style = MaterialTheme.typography.bodySmall)
    }
}
