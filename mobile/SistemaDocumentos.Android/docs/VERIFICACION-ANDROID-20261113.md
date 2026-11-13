# Verificación Android — 13 de noviembre de 2026

Base de trabajo confirmada: `develop`, `55affec7977a2c889f69bb192a1d65d662a2c379`, árbol limpio al iniciar y mismo HEAD remoto. Cambios limitados a Android, documentación y ampliación compatible del perfil actual de API/Web. No hay migración de esquema en este candidato.

## Resultado funcional

Se completaron guardado explícito de PDF con el selector de Android, ampliación del visor, contexto institucional en Perfil, ocultación de menús privados para cuentas sin asignación conocida, recuperación de permisos de cámara, permiso opcional LAN para API37, retorno visible, salida del modo público al volver a Inicio, limpiar filtros, conservación del año al actualizar el dashboard, recuperación manual del seguimiento de lotes y conservación del detalle cuando falla un metadato auxiliar.

El [inventario](ALCANCE-ANDROID.md) distingue los flujos Android de la administración que continúa en Web. No se incorporaron automáticamente editor de plantillas, altas institucionales ni importación Excel como requisitos móviles.

## QA y límites de datos

- Nueva base `sistemadocs_v1_qa_20261113`, en instancia sintética de loopback `127.0.0.1:33508`, partiendo de 70 documentos ficticios de la QA anterior verificada.
- Usuario SQL nuevo limitado a CRUD sobre esa base; storage copiado con verificación de hash, directorio de claves nuevo y CA TLS independiente. API Staging exclusiva en `https://127.0.0.1:17691`; worker de lotes deshabilitado.
- Antes de emitir se acreditaron UUID/puerto/datadir, ausencia de los nombres protegidos en esa instancia, privilegios del usuario, configuración/proceso/assembly efectivos y disponibilidad HTTPS con validación de nombre y cadena.
- Resultado: 73 documentos sintéticos, tres emisiones previstas. La repetición y recuperación conservaron identidades; no se observaron documentos duplicados en los casos ejecutados.
- No se conectaron ni se emitieron documentos en `sistema_documentos` ni `sistema_documentos_clean_20261014_01a13d35`. No se arrancó el perfil Development habitual.

## Pruebas y evidencia

Total instrumentado aprobado: 11 casos (bootstrap1, API3, interfaz3 y reconciliación4), todos en AVD Android17/API37 acreditado.

| Comprobación | Resultado / alcance |
|---|---|
| Pruebas JVM | 69 aprobadas, cero errores/fallos/omisiones, también en copia limpia de fuentes. Incluyen cuatro regresiones nuevas de contexto institucional y una de metadatos auxiliares indisponibles. |
| Bootstrap instrumentado | 1 caso aprobado; fixture cifrado al Keystore del AVD y acreditación firmada antes de crear Application. |
| API Android nativa | 3 casos aprobados: sesiones/Keystore/permisos, generación individual/PDF/QR/idempotencia y cambio de contraseña con invalidación de sesión y restauración de la cuenta ficticia. |
| Recuperación de emisión | 4 fases aprobadas: respuesta perdida después de COMMIT, reinicio app/API, API realmente detenida antes de confirmar y reintento persistente con la misma preparación tras reinicios. |
| Interfaz | 3 casos aprobados: guardar/compartir PDF, ampliación, navegación, búsquedas, lotes, firmantes, estadísticas, roles, orientación, texto al 130%, error/reintento de conexión, validación pública y cámara denegada. Registro conjunto final: `OK (3 tests)`. |
| PDF exportado | El archivo guardado por el selector Android coincide byte por byte con el PDF canónico del storage QA: 138733 bytes, SHA256 `505919e952de8217645251e7429e8f0494e110dda3ae295774bda14625f73017`. El hash definitivo se conserva en `pdf-export-evidence.json`. |
| Compilaciones Android | Debug, Release sin firma y APK instrumentado compilados. |
| Lint | Debug y Release completos: cero errores; cinco avisos por variante (`EmptySuperCall` y cuatro `UseKtx`). |
| API/Web | Solución Release y publicación local correctas; cuatro programas de regresión pura ejecutados, consulta NuGet sin dependencias vulnerables reportadas. Ningún harness histórico de base real ejecutado. |
| Seguridad del candidato | Inspección de archivos versionables sin hallazgos de las reglas de claves/tokens/artefactos privados; ZIP/APK y manifiestos inspeccionados. No constituye un análisis universal de vulnerabilidades. |

Se conservaron los intentos fallidos y las repeticiones de QA. Hubo correcciones de preparación del SDK local y de automatización de interfaz (scroll, nodos Compose reemplazados y foco con teclado), además de recuperación de preflight del host durante reconciliación. No se borró una identidad de emisión pendiente para conseguir una prueba aprobada. Un rechazo de la guarda o una instrumentación interrumpida no cuenta como caso aprobado.

## Teléfono físico

Redmi Note 9S, Android 12/API 31. MIUI bloqueó instalación directa por ADB; el usuario instaló manualmente el APK QA copiado a Descargas. Se configuró la API QA por USB mediante `adb reverse`. El usuario escaneó con la cámara un QR de un documento ficticio y confirmó «Documento válido»; una captura posterior muestra ese resultado, el folio y la institución ficticios.

Esta evidencia acredita instalación, arranque, cámara y validación pública por USB en ese teléfono. Los flujos autenticados completos se probaron en emulador. No acredita LAN/Internet ni el permiso LAN de Android 17 en un teléfono físico. La guarda instrumentada sigue limitada al AVD acreditado; no se debilitó para probar el teléfono.

## APK locales

| Archivo | Uso | SHA256 |
|---|---|---|
| `SistemaDocs-debug.apk` | Instalable para desarrollo, confianza de sistema, sin CA QA | `d48901022de1d102ab3675d2ad762e8a67ec923120f3039a4aff5002c9fdc08d` |
| `SistemaDocs-release-unsigned.apk` | Release compilado; necesita firma antes de instalar/distribuir | `a73a2597eb5e93f8796f2b404b23e2ae3304d0f70b1b2866cb259a509e9b4640` |
| `SistemaDocs-QA-debug.apk` | Candidato probado en AVD/Redmi; CA pública temporal de esta QA | `21b362efb602a6dd0cc81c391c1e8cf9bb036dc8c657551b449de287f264ffe8` |

Los APK y las evidencias locales quedan fuera de Git. `artifact-integrity.json` registra tamaños/hashes y `android-source-equivalence.json` vincula las fuentes de Android con la copia limpia compilada. La DLL API ejercitada y la producida por los checks .NET tienen el mismo SHA256.

## Pendientes antes de distribución

Firma de Release y custodia de claves, canal de distribución e infraestructura HTTPS accesible; prueba autenticada completa en el teléfono, transporte LAN/Internet y permiso LAN en Android 17 físico. Accesibilidad avanzada/TalkBack y una matriz amplia de dispositivos no están certificadas. Las funciones administrativas que permanecen en Web requieren una decisión de alcance si se desean también en Android.

No se desplegó producción ni se modificó `main` o su configuración. El cierre local registra los commits y el estado de publicación del candidato.
