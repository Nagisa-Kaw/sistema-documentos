# SistemaDocs para iOS

App nativa en SwiftUI (iOS 17 o posterior, iPhone y iPad), equivalente a la app Android de
`../SistemaDocumentos.Android`. Consume la misma API (`https://sistemadocs.com/api/...`).

Incluye: inicio de sesión con renovación y revocación de sesión (tokens en el Llavero del dispositivo),
cambio de contraseña, inicio/estadísticas, búsqueda paginada con filtros, detalle documental con firmas,
PDF oficial (visor PDFKit, compartir/guardar), validación por código, URL QR, folio, cámara o foto,
emisión individual con recuperación de emisiones inciertas, seguimiento y acciones de lotes, y gestión
de firmantes. La API decide permisos y genera folio, QR y PDF.

## Compilar sin Mac (GitHub Actions)

El flujo `.github/workflows/ios.yml` corre en una Mac de GitHub: genera el proyecto con XcodeGen,
ejecuta las pruebas en el simulador y publica el artefacto **SistemaDocs-iOS-sin-firma** con
`SistemaDocs-sin-firma.ipa`.

## Instalar en tu iPhone desde Windows (pruebas, cuenta Apple gratuita)

1. Descarga el artefacto del flujo (pestaña *Actions* del repositorio) y descomprímelo.
2. Instala iTunes (versión web de Apple, no la de Microsoft Store) y [Sideloadly](https://sideloadly.io).
3. Conecta el iPhone por cable, abre Sideloadly, arrastra el `.ipa`, escribe tu Apple ID y pulsa *Start*.
4. En el iPhone: Ajustes › General › VPN y gestión de dispositivos › confía en tu Apple ID.
   En iOS 16+ activa también Ajustes › Privacidad y seguridad › Modo de desarrollador.

Con una cuenta gratuita la instalación dura 7 días; después se repite el paso 3.
Para distribuir a más personas (TestFlight o App Store) se necesita Apple Developer Program (99 USD/año).

## Compilar con Mac

```bash
brew install xcodegen
cd mobile/SistemaDocumentos.iOS && xcodegen generate && open SistemaDocs.xcodeproj
```

El servidor se fija en `API_ORIGIN` de `project.yml` (por defecto `https://sistemadocs.com/`).
