package org.sistemadocumentos.android.ui

import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.graphics.vector.PathParser
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import org.sistemadocumentos.android.navigation.Destination

enum class Appearance(val label: String) { SYSTEM("Según el sistema"), LIGHT("Claro"), DARK("Oscuro") }
val LocalAppearance = staticCompositionLocalOf { Appearance.SYSTEM }
val LocalChangeAppearance = staticCompositionLocalOf<(Appearance) -> Unit> { {} }

private val Light = lightColorScheme(
    primary = Color(0xFF2555A3), onPrimary = Color.White, primaryContainer = Color(0xFFDFE9FF), onPrimaryContainer = Color(0xFF163667),
    secondary = Color(0xFF006B61), secondaryContainer = Color(0xFFD5F3EA), onSecondaryContainer = Color(0xFF004D45),
    tertiary = Color(0xFF795900), background = Color(0xFFF6F8FC), surface = Color(0xFFF6F8FC),
    surfaceContainer = Color(0xFFEDF1F8), surfaceContainerLow = Color.White, surfaceContainerHigh = Color(0xFFE5EBF4),
    onSurface = Color(0xFF192538), onSurfaceVariant = Color(0xFF526078), outlineVariant = Color(0xFFD8DFEB))
private val Dark = darkColorScheme(
    primary = Color(0xFFAFC9FF), primaryContainer = Color(0xFF254779), onPrimaryContainer = Color(0xFFDFE9FF),
    secondary = Color(0xFF93D7C7), secondaryContainer = Color(0xFF124F47), onSecondaryContainer = Color(0xFFCDF3E8),
    background = Color(0xFF101824), surface = Color(0xFF101824), surfaceContainerLow = Color(0xFF182332),
    surfaceContainer = Color(0xFF1E2A3C), surfaceContainerHigh = Color(0xFF29364A), onSurface = Color(0xFFE3E9F4), onSurfaceVariant = Color(0xFFB7C4D9))

@Composable fun SistemaDocsTheme(appearance: Appearance, onAppearance: (Appearance) -> Unit, content: @Composable () -> Unit) {
    val dark = when (appearance) { Appearance.SYSTEM -> isSystemInDarkTheme(); Appearance.DARK -> true; Appearance.LIGHT -> false }
    CompositionLocalProvider(LocalAppearance provides appearance, LocalChangeAppearance provides onAppearance) {
        MaterialTheme(colorScheme = if (dark) Dark else Light,
            shapes = Shapes(extraSmall = RoundedCornerShape(8.dp), small = RoundedCornerShape(12.dp), medium = RoundedCornerShape(20.dp), large = RoundedCornerShape(28.dp)),
            typography = Typography(
                headlineLarge = TextStyle(fontFamily = FontFamily.SansSerif, fontWeight = FontWeight.Bold, fontSize = 32.sp, lineHeight = 38.sp, letterSpacing = (-.7).sp),
                headlineSmall = TextStyle(fontWeight = FontWeight.Bold, fontSize = 24.sp, lineHeight = 30.sp),
                titleLarge = TextStyle(fontWeight = FontWeight.SemiBold, fontSize = 22.sp, lineHeight = 28.sp),
                titleMedium = TextStyle(fontWeight = FontWeight.SemiBold, fontSize = 16.sp, lineHeight = 24.sp)), content = content)
    }
}

/** Small local vector set: no network fonts or downloaded icon packs. */
object DocsIcons {
    private fun vector(name: String, data: String) = ImageVector.Builder(name, 24.dp, 24.dp, 24f, 24f)
        .addPath(PathParser().parsePathString(data).toNodes(), fill = SolidColor(Color.Black), pathFillType = androidx.compose.ui.graphics.PathFillType.EvenOdd).build()
    val Document = vector("Documento", "M6,2 L14,2 L20,8 L20,22 L4,22 L4,2 Z M6,4 L6,20 L18,20 L18,9 L13,9 L13,4 Z M8,12 L16,12 L16,14 L8,14 Z M8,16 L15,16 L15,18 L8,18 Z")
    val Home = vector("Inicio", "M2,11 L12,2 L22,11 L20,13 L19,12 L19,22 L14,22 L14,15 L10,15 L10,22 L5,22 L5,12 L4,13 Z")
    val Scan = vector("Escanear", "M3,3 L10,3 L10,5 L5,5 L5,10 L3,10 Z M14,3 L21,3 L21,10 L19,10 L19,5 L14,5 Z M3,14 L5,14 L5,19 L10,19 L10,21 L3,21 Z M19,14 L21,14 L21,21 L14,21 L14,19 L19,19 Z M7,7 L11,7 L11,11 L7,11 Z M13,7 L17,7 L17,11 L13,11 Z M7,13 L11,13 L11,17 L7,17 Z M13,13 L15,13 L15,15 L17,15 L17,17 L13,17 Z")
    val Add = vector("Generar", "M11,4 L13,4 L13,11 L20,11 L20,13 L13,13 L13,20 L11,20 L11,13 L4,13 L4,11 L11,11 Z")
    val Layers = vector("Lotes", "M12,2 L23,8 L12,14 L1,8 Z M3,12 L12,17 L21,12 L23,13 L12,20 L1,13 Z M3,17 L12,22 L21,17 L23,18 L12,24 L1,18 Z")
    val Person = vector("Perfil", "M8,3 L16,3 L18,7 L16,11 L8,11 L6,7 Z M4,15 L9,13 L15,13 L20,15 L21,22 L3,22 Z")
    val Chart = vector("Estadísticas", "M3,20 L3,11 L7,11 L7,20 Z M10,20 L10,4 L14,4 L14,20 Z M17,20 L17,8 L21,8 L21,20 Z")
    val Menu = vector("Menú", "M3,5 L21,5 L21,7 L3,7 Z M3,11 L21,11 L21,13 L3,13 Z M3,17 L21,17 L21,19 L3,19 Z")
    val Back = vector("Volver", "M12,3 L3,12 L12,21 L14,19 L8,13 L22,13 L22,11 L8,11 L14,5 Z")
    val Check = vector("Confirmado", "M3,12 L8,17 L21,4 L23,6 L8,21 L1,14 Z")
    val Settings = vector("Ajustes", "M3,5 L21,5 L21,7 L3,7 Z M7,2 L9,2 L9,10 L7,10 Z M3,17 L21,17 L21,19 L3,19 Z M15,14 L17,14 L17,22 L15,22 Z")
    val Lock = vector("Seguridad", "M6,10 L6,5 L9,2 L15,2 L18,5 L18,10 L21,10 L21,22 L3,22 L3,10 Z M8,10 L16,10 L16,6 L14,4 L10,4 L8,6 Z M11,14 L11,18 L13,18 L13,14 Z")
    fun forDestination(to: Destination): ImageVector = when (to.menuDestination()) {
        Destination.HOME -> Home; Destination.DOCUMENTS -> Document; Destination.SCAN -> Scan
        Destination.GENERATE -> Add; Destination.LOTS -> Layers; Destination.STATS -> Chart
        Destination.SETTINGS -> Settings; else -> Person
    }
}
