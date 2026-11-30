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

## Mobile 2.0: instalación y entornos

La instalación institucional abre directamente el acceso por correo/contraseña. La dirección HTTPS se incorpora al compilar; no se pide al usuario escribir URL, IP, puerto ni instalar certificados. Si no se proporciona el endpoint, la aplicación muestra **Servicio pendiente de activación** y no intenta conectar a un destino inventado.

| Build | Endpoint de Gradle | Configuración técnica | Confianza TLS |
|---|---|---|---|
| `debug` (Desarrollo) | `developmentApiUrl` | Ajustes → Herramientas de desarrollo | Sistema |
| `qa` (paquete separado `.qa`) | `qaApiUrl` | Solo QA | Sistema y CA pública temporal explícita |
| `release` (Institucional) | `productionApiUrl` | No permite cambiar servidor; ignora preferencias antiguas | Solo sistema |

Las propiedades se suministran al build o mediante el `gradle.properties` privado del entorno de compilación. Un `local.properties` antiguo no incorpora automáticamente una CA. No hay endpoint público verificado en este repositorio.

```powershell
# Solo después de contar con el origen institucional HTTPS real y verificado:
.\gradlew.bat verifyProductionReadiness :app:assembleRelease "-PproductionApiUrl=$env:SISTEMADOCS_PRODUCTION_ORIGIN"
# QA ficticia acreditada; la CA es pública, nunca PFX ni clave privada:
.\gradlew.bat :app:assembleQa "-PqaApiUrl=$env:SISTEMADOCS_QA_ORIGIN" "-PqaCaFile=$env:SISTEMADOCS_QA_PUBLIC_CA"
```

`verifyProductionReadiness` rechaza una configuración vacía o un origen de desarrollo; es una comprobación del build, no prueba hosting, DNS ni disponibilidad pública. Release se entrega **sin firma**. Consulta [activación y verificación Mobile 2.0](SistemaDocumentos.Android/docs/MOBILE-2.0.md) para los requisitos externos y las pruebas realizadas.

Los permisos de cámara se solicitan al abrir el escáner; si se deniegan, continúa disponible la consulta manual. La red local solo corresponde a entornos técnicos. Los PDF usan caché privada; Guardar/Compartir abre los selectores de Android. Las copias exportadas permanecen fuera de la caché tras cerrar sesión. La API conserva la autoridad sobre permisos, institución, folio, QR, firmas y PDF oficial.

Las pruebas instrumentadas exigen una acreditación firmada y vigente del entorno QA antes de crear la Application. No ejecutes los harnesses históricos contra una base habitual. Un fallo de la guarda no equivale a una prueba funcional aprobada.
