# Estabilización Android: lote 1

15 de octubre de 2026. Alcance autorizado: Android y sus pruebas, exclusivamente en `develop`; sin publicación ni cambios de API/Web/base de datos.

## Instrumentación cerrada hasta verificar QA

`GuardedQaRunner` llama a `QaIsolationGate` antes de `super.newApplication`. La puerta rechaza **toda** instrumentación, incluida la preparación del fixture, antes de crear la Application, restaurar una sesión o abrir una Activity. El manifiesto del APK de pruebas debe declarar ese runner. `QaFixture.read` y el lector legado de `DeviceQaTest` contienen además la misma guarda antes de leer credenciales.

No hay un entorno QA certificado disponible. Por eso no se acepta un nombre de host que contenga “qa”, un nombre de base declarado por el fixture ni un parámetro `allowWrites=true` como prueba de aislamiento. **No existe bandera de bypass.** Una ejecución rechazada no cuenta como una prueba aprobada de login/generación.

La habilitación posterior requiere revisión de evidencia externa al fixture: proceso/servicio y endpoint reales, configuración efectiva de conexión, usuario MySQL limitado a una base QA nueva, storage y claves propios, y rechazo de la principal `sistema_documentos`, la candidata `sistema_documentos_clean_20261014_01a13d35`, sus rutas y servicios. También debe detectar alias/junctions y discrepancias entre configuración inspeccionada y proceso que atiende el puerto. No se implementó un endpoint nuevo de diagnóstico ni se publicó información de conexiones.

Las pruebas JVM usan únicamente servidores MockWebServer ligados a loopback que ellas mismas crean. Un puerto ocupado hace fallar su creación; no se reutiliza un servicio existente. No abren MySQL. El código de la puerta solo se compila en los conjuntos de pruebas, no en el APK de la aplicación.

La configuración Kotlin de fuentes compartidas sigue la [documentación oficial de Kotlin integrado en AGP](https://developer.android.com/build/migrate-to-built-in-kotlin); las carpetas se incorporan a `AndroidSourceSet.kotlin`.

## Frontera de sesión

`SessionBoundary` asigna una revisión y un ámbito de caché a cada sesión local. Logout, 401 definitivo, cambio de servidor, sustitución de login y cambio de contraseña usan la misma invalidación. Se retiran tokens/perfil y se notifica tanto a los archivos como al ViewModel, aunque uno de los pasos de limpieza falle.

El almacenamiento Android borra la clave de descifrado de Keystore además del archivo cifrado y del temporal. Las respuestas anteriores a una invalidación no pueden guardar nuevos tokens ni repoblar el estado documental de una sesión posterior. El ViewModel retira búsquedas, filtros, publicaciones, valores, preparación, detalles, imágenes y resultados, y detiene el polling. Una denegación 403 o una indisponibilidad 503 durante una sesión verificada no provoca un logout.

El primer 401 puede intentar la renovación de credenciales; el 401 de renovación o el segundo 401 de la operación invalidan la sesión. Una respuesta tardía de una sesión anterior no puede invalidar un login nuevo. El logout conserva el comportamiento actual del servidor, que revoca otras sesiones de la cuenta; no se cambió el contrato de autenticación.

## PDF privados y archivos compartidos

Los PDF nuevos se descargan en `cache/official-pdf/sessions/<ámbito>/`. La invalidación retira únicamente los archivos de ese ámbito. Una descarga que termine con una revisión obsoleta se descarta y no vuelve a aparecer en pantalla.

Al solicitar compartir se crea una copia con nombre aleatorio en `cache/shared-pdf/`, y solo esa copia obtiene el URI y permiso temporal de lectura del share intent. No se elimina esa copia al cerrar sesión, cambiar de servidor ni barrer cachés de sesiones antiguas. No se manipulan copias guardadas por otras aplicaciones ni almacenamiento externo. Android puede recuperar su caché; no se promete conservación permanente.

Los PDF sueltos preexistentes en el directorio antiguo se conservan: la versión anterior no registraba si tenían un permiso de compartición aún en uso. Se mantiene la ruta antigua de FileProvider para no romper esos permisos. No se afirma que todos los archivos legados sean privados ni se borran suponiéndolo. Su clasificación/retención requiere una decisión aparte.

Ya no se interpreta “15 minutos” como una caducidad garantizada. La limpieza se vincula al fin de sesión y a ámbitos abandonados; no elimina el PDF activo al volver a la aplicación solo por su antigüedad.

## Búsqueda y estadísticas

El formulario añade `firmante` (texto), `lote` (UUID completo) y `fecha` (AAAA-MM-DD), de acuerdo con `DocumentoBusquedaFiltro`. Se conservan los filtros anteriores y la paginación. Fechas inexistentes y UUID incompletos se rechazan antes del HTTP; Retrofit codifica los valores.

`Dashboard.constancias` procede exclusivamente del campo `constancias` de la API. Es nullable: si falta, la UI muestra “dato no disponible en la API”, sin inventar un cero, calcularlo a partir del total ni introducir datos de demostración.

## Resultado de emisión incierto

Antes de enviar `POST generar`, la app crea y sincroniza un archivo de bloqueo vacío en `noBackupFilesDir`. No contiene datos de usuario/documento, claves, folios, valores ni una clave de idempotencia. Es un **bloqueo preventivo local**, no una implementación de idempotencia persistente de servidor.

Mientras está ocupado no se permite preparar ni confirmar otra emisión. Una respuesta de confirmación con identidad de documento válida libera el bloqueo de la petición activa. Si no puede confirmarse la respuesta, incluyendo timeout, cancelación, error de red, cuerpo inválido o 5xx, el bloqueo permanece. Cerrar sesión, cambiar de cuenta/servidor o reiniciar la app no lo retira. No hay botón para declarar manualmente un fracaso ni para borrar el bloqueo desde la UI.

Se adopta una decisión conservadora: una respuesta de error al confirmar también requiere revisión, aunque después se determine que el servidor rechazó la petición antes de emitir. Se evita deducir que cualquier error significa rollback. El coste es que la emisión puede quedar bloqueada innecesariamente hasta que exista un mecanismo fiable de reconciliación.

No se reintenta una confirmación por timeout. La renovación ante un 401 explícito utiliza la preparación existente y no crea una nueva; conserva el comportamiento del repositorio. No se cambia el contrato ni la lógica de replay en memoria del servidor.

Una confirmación conocida se muestra antes de consultar metadatos auxiliares: un error de firmas/búsqueda posterior no se presenta como fracaso de emisión. Si la sesión cambió antes de recibir el resultado, no se muestra información privada de la sesión anterior y el bloqueo permanece para revisión.

Esta medida no coordina otros dispositivos ni evita un bypass mediante desinstalación/borrado de datos. No permite recuperar el resultado tras un reinicio ni demuestra que una operación haya fallado. La solución completa requiere la [propuesta de reconciliación](PROPUESTA-RECONCILIACION-EMISION.md), pendiente de autorización.

## Validación y límites

Se compilan Debug, Release sin firma y el APK instrumentado; se ejecutan lint y pruebas unitarias no destructivas. El informe externo del lote conserva los resultados finales y los hashes anteriores/posteriores de cada archivo.

Las pruebas nuevas comprueban invalidación y respuestas tardías, preservación de 403/503, envío de filtros reales, ausencia de estadística inventada, limpieza por sesión conservando copias compartidas y un timeout real de MockWebServer después de recibir el POST. El bloqueo se vuelve a leer desde disco con otra instancia para comprobar reinicio.

No se inició servicio ni emulador, no se ejecutó instrumentación y no se probó con datos reales. Keystore, FileProvider/selector Android, cámara, permisos por rol HTTP y generación contra la API real quedan pendientes. No se certifica funcionamiento integral.
