# Verificación de SistemaDocs Mobile 2.0 · 24 de noviembre de 2026

Se partió de un árbol limpio en `develop`, en `c4f0f640951d5dffd921af2244849166fdfce20c`. Las pruebas de integración usaron Android 17/API 37 en un emulador nuevo y un backend local con cuentas y documentos ficticios. Los resultados de la campaña del 13 de noviembre se conservaron por separado.

## Compilación e instalación

| APK local | Uso comprobado | SHA-256 |
| --- | --- | --- |
| SistemaDocs-Mobile2-dev.apk | Desarrollo, firma Debug. Sin origen incorporado muestra «Servicio pendiente de activación». | `f8f8b93fcc9c4bc9d45731d5ee478082eac125237e9a2a1e784303c87c7e9a3e` |
| SistemaDocs-Mobile2-QA.apk | Paquete separado, origen HTTPS y CA pública del laboratorio. Su hash está vinculado a la acreditación de QA. | `97f49975843b76169130e8ae3450d9213273548c5832debcb7fc3d3010d3fe6d` |
| SistemaDocs-Mobile2-release-unsigned.apk | Candidato institucional sin origen público. Requiere configuración y firma autorizada para su distribución. | `2995b4da86981bf7009b15412108dc5dd537b400a95ec22cd5c848d62da0c327` |

Los APK, capturas y registros están en la carpeta local `android-20261124-mobile2` del proyecto Documentos institucionales. La captura inicial de la versión anterior es `screenshots/before-login-ready.png`. Las capturas `mobile2-first-install.png` y `after-pending-activation.png` muestran respectivamente un servicio configurado en QA y un build sin origen. `mobile2-dark-settings.png` corresponde al modo oscuro.

## Comandos y resultados

Desde `mobile/SistemaDocumentos.Android` con el SDK configurado y el JDK de Android Studio:

```powershell
.\gradlew.bat :app:assembleDebug :app:assembleRelease :app:testDebugUnitTest :app:lintDebug :app:lintRelease
.\gradlew.bat :app:assembleQa :app:assembleQaAndroidTest -PinstrumentationVariant=qa "-PqaApiUrl=$origenQa" "-PqaCaFile=$caPublicaQa" "-PqaProofDir=$acreditacionFirmada"
```

La segunda línea requiere los insumos de un laboratorio acreditado, incluidos los fixtures cifrados antes de ejecutar las pruebas funcionales. Se usó el runner `GuardedQaRunner` con el paquete `org.sistemadocumentos.android.qa`. Las fases de reconciliación requieren coordinación con el proceso real de la API de QA.

- **75 pruebas JVM** pasaron, incluidas seis nuevas sobre selección del origen y salud del servicio. Se verificaron el límite de tres solicitudes, la recuperación ante errores transitorios, el tratamiento de errores de autorización y el rechazo de una respuesta de salud inesperada.
- **Configuración de producción.** La comprobación de activación rechazó el origen ausente, HTTP y localhost. Se comprobó la firma de desarrollo con `apksigner` y que el APK Release carece de firma.
- **PDF.** Los 138 733 bytes guardados con el selector del sistema coincidieron con los del PDF oficial del almacenamiento de QA. SHA-256 `505919e952de8217645251e7429e8f0494e110dda3ae295774bda14625f73017`.
- **Lint Debug y Release.** Ambas variantes terminaron con cero errores y seis advertencias por variante, cinco de `UseKtx` y una de `EmptySuperCall`.

### 12 pruebas instrumentadas aprobadas

| Grupo | Casos | Evidencia |
| --- | ---: | --- |
| Preparación de QA | 1 | Admisión al entorno aislado y fixtures cifrados. |
| Primera instalación | 1 | El origen venía en el APK, sin valor previo en preferencias. Aparecieron las credenciales directamente y se comprobó el tema oscuro en Ajustes. |
| API desde Android | 3 | Sesiones, permisos, cambio de contraseña, generación ficticia, PDF y QR del servidor. |
| Interfaz | 3 | Login, búsqueda, detalle, PDF, guardar y compartir, lotes, navegación a generación, perfil y firmantes. También denegación de cámara, validación, corte de conexión, orientación y texto grande. |
| Reconciliación | 4 | Pérdida de respuesta después del commit, recuperación con la identidad original tras reiniciar, caída efectiva de la API antes de confirmar y reintento con la misma preparación persistida. |

La base ficticia pasó de 73 a 76 documentos en toda la campaña. El incremento corresponde a una emisión en las pruebas de API y dos en reconciliación. Las cuatro fases pasaron conservando los registros pendientes a través de los reinicios. El registro de aislamiento informa cero conexiones a las bases protegidas.

Los intentos de interfaz anteriores se conservaron en el laboratorio. Hubo interferencia al abrir otra variante durante una ejecución y se corrigió la automatización para esperar controles habilitados, identificar el menú desplazable, reobtener los campos de Compose y restablecer los indicadores de denegación de cámara entre repeticiones. La clase completa volvió a ejecutarse con las tres pruebas aprobadas sobre el mismo APK QA. En el primer intento de coordinar la reconciliación, el script de host interpretó un marcador ausente como JSON. Se corrigió la lectura antes de la primera emisión de esa secuencia.

## Entorno y límites

Se reutilizó el runtime del backend de QA anterior. Se compararon los hashes de 343 archivos fuente del backend con su manifiesto previo, con cero diferencias. La instancia MySQL aislada usó la base ficticia `sistemadocs_v1_qa_20261113`. Se renovaron el TLS del laboratorio y la acreditación del candidato. El emulador accedió por redirección local. Se protegieron las dos bases institucionales indicadas por el titular.

La cobertura corresponde a un emulador API 37. La validación física de la óptica de la cámara, el uso con lector TalkBack en un teléfono real, otras versiones de Android y la conectividad desde Internet quedan fuera de la evidencia observada. Los requisitos de activación pública están en [Mobile 2.0](MOBILE-2.0.md).
