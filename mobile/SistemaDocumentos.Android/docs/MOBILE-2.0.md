# SistemaDocs Mobile 2.0

Implementación sobre la aplicación Android existente, conservando Kotlin, Compose, ViewModel, repositorio Retrofit, límites de sesión, Keystore y reconciliación persistente. Base: `develop`, `c4f0f640951d5dffd921af2244849166fdfce20c`.

## Experiencia y alcance

Tema Material 3 propio azul institucional/verde, tipografía jerarquizada, superficies con radios amplios, iconos vectoriales locales, navegación inferior y menú completo. Login sin configuración de servidor, dashboard con métricas y accesos rápidos, búsqueda y resultados con estado, detalle, visor PDF, pasos de generación, lotes, validación y cámara, perfil y ajustes. Apariencia clara, oscura o del sistema persistente; controles táctiles, etiquetas de accesibilidad y avisos anunciados como región viva. Los formularios y páginas admiten desplazamiento y teclado.

Se mantienen estadísticas, firmantes y controles por permisos. La administración de plantillas, cuentas/instituciones e importación Excel sigue en Web, conforme al alcance anterior. No hay una nueva API, migración ni cambio de base de datos de producción.

## Instalación institucional

El origen HTTPS de la API se incorpora a `BuildConfig.API_ORIGIN`. Producción ignora cualquier `api-origin` guardado por una versión técnica anterior y rechaza cambios en `AppContainer.configure`. Los ajustes de producción no presentan URL, puertos, certificados ni herramientas técnicas.

Sin un origen incorporado, se muestra **Servicio pendiente de activación**; los controles de acceso y consulta pública permanecen deshabilitados. Este candidato no contiene un dominio público inventado y no acredita disponibilidad por Internet.

| Variante | Propiedad de build | Paquete | TLS y configuración |
|---|---|---|---|
| Debug / Desarrollo | `developmentApiUrl` | Existente | CA del sistema; herramientas técnicas en Ajustes |
| QA | `qaApiUrl` | Existente + `.qa` | CA del sistema y, si se suministra `qaCaFile`, CA pública temporal de QA |
| Release / Institucional | `productionApiUrl` | Existente | CA del sistema; sin cambio de servidor desde la app; sin firma de distribución |

`qaCaFile` no se lee automáticamente de `local.properties` y solo afecta a QA. Los fixtures, pruebas de aislamiento, acreditaciones y certificados privados no entran en las APK normales. No se desactiva TLS, no se aceptan certificados arbitrarios ni tráfico HTTP.

La comprobación de disponibilidad usa `GET /health/ready`, exige estado `Healthy` y realiza hasta tres intentos ante conexión interrumpida o HTTP 502/503/504, con esperas acotadas y seis segundos de límite por solicitud. Los errores de permisos, TLS y respuesta inesperada no se reintentan automáticamente. Se ejecuta al arrancar con endpoint y puede solicitarse desde Ajustes. No reenvía credenciales ni emisiones. Las operaciones pendientes conservan la política anterior de reconciliación con la misma preparación e identidad.

## Activación externa pendiente

Se necesitan estos datos y trabajos para que una instalación funcione fuera del equipo de desarrollo:

1. **Origen HTTPS definitivo de la API institucional**, con DNS público controlado y puerto 443. Debe servir la API; una dirección Web sin las rutas API no basta. El servidor debe ser accesible desde redes externas.
2. **Hosting y certificado TLS válidos**, con cadena completa confiable por Android y nombre coincidente. No se requiere que el usuario instale una CA. Configurar el backend, almacenamiento, claves y base institucional mediante un despliegue autorizado separado.
3. Verificar externamente `/health/ready`, autenticación móvil/renovación/revocación, permisos y aislamiento, generación/reconciliación, PDF, lotes y validación. El origen público de los QR debe cumplir el contrato actual: host HTTPS institucional compatible con el origen API. Si Web y API usan hosts diferentes, hay que definir y verificar ese contrato antes de distribuir.
4. Cuentas activas y asignación institucional; autorización global explícita solo cuando corresponda. Una cuenta sin acceso no obtiene permisos por instalar la app.
5. **Firma de distribución autorizada**, custodio de claves y canal privado/público elegido por el titular. No se ha firmado Release ni publicado una APK ni desplegado backend como parte de este trabajo.

Con el origen real verificado, suministrarlo al entorno de compilación sin editar el código:

```powershell
.\gradlew.bat verifyProductionReadiness :app:assembleRelease "-PproductionApiUrl=$env:SISTEMADOCS_PRODUCTION_ORIGIN"
```

La tarea comprueba formato y rechaza ausencia de endpoint, IP, puertos alternativos, localhost y sufijos .local/.localhost/.test/.invalid; no prueba propiedad del dominio ni reemplaza las verificaciones externas. `assembleRelease` permite generar la vista previa bloqueada sin endpoint, siempre sin firma.

## Verificación y evidencias

Los resultados del candidato, hashes, capturas antes/después, comandos y limitaciones se registran en `VERIFICACION-MOBILE-2.0-20261124.md` y en la carpeta local `android-20261124-mobile2` del proyecto ChatGPT. Los números históricos de 69 pruebas JVM y 11 instrumentadas son una referencia; no cuentan como ejecución de este candidato.

La instrumentación sigue exigiendo acreditación firmada de API, base ficticia, UUID, puerto, storage, claves, proceso, bytes de configuración/APK, TLS y readiness antes de crear Application. Admite el paquete QA separado y comprueba también que su origen incorporado coincida con el aprobado. Un rechazo no se contabiliza como éxito.
