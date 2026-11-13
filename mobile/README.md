# SistemaDocs para Android

Aplicación nativa en `SistemaDocumentos.Android` (Kotlin, Compose), Android 8.0/API26 o posterior. Consume la misma API institucional que Web y exige HTTPS con certificado confiable.

Incluye autenticación con renovación y revocación de sesiones, cambio de contraseña, contexto institucional, dashboard, búsqueda paginada, detalle documental, PDF privado con visualización/guardado/compartición, generación individual autorizada, recuperación persistente de emisiones inciertas, seguimiento de lotes, validación pública y escáner QR por cámara. La API decide los permisos y produce el folio, QR y PDF oficial.

Consulta el [inventario y alcance móvil](SistemaDocumentos.Android/docs/ALCANCE-ANDROID.md) para distinguir funciones Android, operaciones Web y límites de verificación.

## Compilar

Instala el SDK indicado en `app/build.gradle.kts`, configura `sdk.dir` en un `local.properties` no versionado y usa el wrapper Gradle. No guardes credenciales, claves de firma ni certificados privados en el proyecto.

```powershell
cd mobile/SistemaDocumentos.Android
.\gradlew.bat :app:testDebugUnitTest :app:assembleDebug :app:assembleRelease :app:lint
```

Debug genera `app/build/outputs/apk/debug/app-debug.apk` instalable para desarrollo. Release genera `app/build/outputs/apk/release/app-release-unsigned.apk`: requiere una firma de distribución administrada antes de instalarse o publicarse. La compilación Release impide capturas de pantalla de contenido privado.

## Instalar y conectar

1. Instala el APK Debug de un origen revisado; en equipos que bloquean instalación por USB puede instalarse manualmente desde Archivos.
2. Abre la app y guarda el origen HTTPS de la **API**, sin `/api`, rutas ni datos de autenticación. No uses la URL de Web.
3. Comprueba que el certificado tenga el nombre/IP de esa API y sea confiable. La app no permite omitir TLS.
4. Para un servidor en LAN, Android17/API37 o posterior ofrece el permiso explícito de red local. Para la cámara, solicita el permiso al abrir el escáner; si se deniega, conserva consulta manual y acceso a Ajustes.
5. Inicia sesión con una cuenta autorizada y revisa Perfil. La institución se administra en Web; una cuenta sin asignación ni autorización global explícita no obtiene acceso documental.
6. Los PDF se descargan en caché privada. «Guardar PDF» abre el selector de Android; «Compartir PDF» abre el selector de aplicaciones y entrega una copia con permiso temporal. Las copias elegidas fuera de la app no se retiran al cerrar sesión.

Las pruebas instrumentadas exigen una acreditación firmada y vigente del entorno QA antes de crear la Application. No ejecutes los harnesses históricos contra una base habitual. Un fallo de la guarda no equivale a una prueba funcional aprobada.
