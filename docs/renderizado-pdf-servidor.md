# PDF oficial generado por el servidor

## Auditoría previa (29 de septiembre de 2026)

Etapa A completada: los dos commits aprobados de preparación para producción se publicaron sin force push. HEAD, origin/develop y referencia remota quedaron en `64e5f6a29065024a29e2b243a1b75fa8156bf07f`. Todo cambio de esta fase posterior es exclusivamente local en develop.

Flujo encontrado:

1. DocumentosService.PrepareCoreAsync consulta publicación/versiones, valida catálogos, resuelve firmantes privados y variables, reserva folio y crea token/código. Devuelve un diseño resuelto al navegador.
2. documento-renderer.js usa Fabric 7.4.0, qrcode-generator y jsPDF. Fabrica un StaticCanvas y rasteriza a PNG a escala 3; lo añade a un PDF de una página con dimensiones en puntos.
3. documentos-api.js envía preparacionId + pdfBase64 al confirmar. Reemisión envía también idempotencia. lotes-documentos.js hace el mismo render y envío para cada fila.
4. DocumentosService.GeneratePreparedAsync contiene el núcleo transaccional: actor, replay de operación persistida, expiración, publicación/catálogos/firmantes, archivo pendiente, Recurso, Documento/Datos/Emision/Firmas, callback de lote o sustitución, promoción y commit. Rollback limpia archivos.
5. La preparación individual está en memoria y se consume antes de ejecutar. Lotes y ReemisionSolicitud conservan preparación/idempotencia en MySQL; sus bloqueos FOR UPDATE serializan confirmación. La sustitución cancela el original dentro de la transacción, después de insertar el nuevo documento.
6. El servidor valida el sobre PDF y SHA, pero no puede garantizar que los bytes del cliente representan el diseño autorizado. El editor exporta JSON/preview/PDF de diseño de forma independiente; esa exportación no es una emisión oficial.
7. FirmanteDesignResolver reconstruye el grupo institucional con Firma/Recurso/Sello privados, nombre/cargo/institución y bindings de versión; el JSON no decide el contenido de esos componentes. Las imágenes normales están incrustadas en diseños privados. No hay endpoint general de render.
8. Fabric en las vistas procede de CDN; jsPDF/QR ya están locales. El editor crea texto Arial; se verificará además el inventario de fuentes guardadas. No se copiarán fuentes comerciales del sistema al repositorio.

## Decisión inicial

Se evalúa Microsoft.Playwright frente a PuppeteerSharp. Preferencia: Playwright .NET con Chromium correspondiente a una versión fijada, un browser reutilizado y contextos efímeros aislados; misma lógica JS de documento, assets compilados locales, sin host HTTP de render. Sandbox explícito y sin red en los contextos. Ningún fallback al PDF cliente.

Antes de cambios estructurales se respaldarán juntos MySQL, App_Data y claves fuera del repositorio y se registrará baseline real de todos los recursos. Esta fase no regenerará archivos históricos. No se requiere una migración si identidad de motor/build se registra en auditoría para nuevas emisiones.

## Implementación final local

`Publicación + preparación autorizada → JSON privado y recursos canónicos → variables/folio/QR/firmantes del servidor → IDocumentPdfRenderer → Chromium aislado → Fabric/jsPDF compartidos → validación del PDF → SHA/Recurso → transacción Documento/Datos/Emisión/Firmas`.

`IDocumentPdfRenderer` separa Documento del motor. `ChromiumDocumentPdfRenderer` es singleton y BackgroundService únicamente para lifecycle/readiness del browser, no un worker durable de lotes. Reutiliza un browser; cada render tiene contexto/página privados y efímeros. No hay host HTTP ni endpoint de render. La página constante y las cuatro librerías están embebidas en el assembly de la API; el mismo `documento-renderer.js` y Fabric se sirven a la Web. Cambiar ese JS requiere recompilar la API para actualizar el asset embebido.

### Dependencias y decisión

| Componente | Versión/licencia | Decisión |
|---|---|---|
| Microsoft.Playwright .NET | 1.63.0, MIT | Cliente oficial .NET, contextos aislados, Windows/Linux, instalación versionada de browsers. Nuevo paquete de producto |
| Driver Playwright | Incluido por el paquete, Apache-2.0 y avisos propios | No confundir su licencia con la MIT del cliente .NET |
| Chromium | Browser del paquete, revisión 1243 / 153.0.8010.12 | Avisos BSD y licencias de terceros; instalado fuera de Git; descarga local aproximada 195.6 MiB más utilidades |
| Fabric | 7.4.0, MIT | Misma versión del editor, ahora local en `/lib/fabric`, sin CDN durante render; LICENSE incluido |
| jsPDF | 4.2.1, MIT | Librería ya existente, PDF de una página rasterizada a escala 3 |
| qrcode-generator | Asset existente, MIT | QR regenerado con URL canónica, no imagen QR del cliente |
| PuppeteerSharp | Alternativa evaluada, MIT | No instalado: duplicaría control del browser sin beneficio necesario para este proyecto |

El paquete .NET referencia Bcl.AsyncInterfaces, ComponentModel.Annotations y System.Text.Json según sus dependencias NuGet; la resolución efectiva se registra en `project.assets.json` generado, no se copia una versión antigua de System.Text.Json al framework net10.0 por decisión manual. Auditoría de paquetes directos/transitivos de toda la solución: sin vulnerabilidades reportadas por los orígenes actuales. Esto no certifica ausencia de vulnerabilidades en Chromium ni sustituye parchearlo. ZXing-C++ 3.1.1 se instaló únicamente en el runtime externo de QA para leer QR, no en el producto.

Fuentes primarias: [Playwright .NET/browsers](https://playwright.dev/dotnet/docs/browsers), [opciones de BrowserType y sandbox](https://playwright.dev/dotnet/docs/api/class-browsertype), [licencia .NET MIT](https://github.com/microsoft/playwright-dotnet/blob/main/LICENSE), [licencia driver Apache-2.0](https://github.com/microsoft/playwright/blob/main/LICENSE), [PuppeteerSharp MIT](https://github.com/hardkoded/puppeteer-sharp/blob/master/LICENSE).

### Instalación y plataforma

Tras build/publish instalar el browser de la misma versión del paquete con el script `playwright.ps1` emitido junto al binario:

```powershell
pwsh backend/SistemaDocumentos.Api/bin/Debug/net10.0/playwright.ps1 install chromium --no-shell
```

En Linux usar el script del publish y `install --with-deps chromium --no-shell`; revisar permisos del usuario del servicio, dependencias del SO, cache del browser y sandbox antes de arrancar. No se ha probado este despliegue en Linux. No se añade Docker/Kubernetes ni servicio externo.

En esta laptop el Chromium descargado produjo `spawn UNKNOWN`; no se ha identificado de forma concluyente la causa del rechazo. No se desactivó protección del SO ni se utilizó `--no-sandbox`. Para QA se configuró explícitamente **solo en User Secrets** `Rendering:ExecutablePath` al Chrome firmado ya instalado; motor observado **154.0.8037.59**, sandbox activado. Es una selección administrativa explícita, no fallback automático. Fuera de Development esa opción debe provenir de configuración externa segura. Para una instalación reproducible preferir el browser fijado del paquete, comprobar que arranca con sandbox y repetir los golden tests después de actualizaciones. Chrome instalado puede actualizarse por su propio canal.

## Contrato de confirmación (ruptura intencional del protocolo antiguo)

| Endpoint | Cuerpo autorizado |
|---|---|
| `POST /api/documentos/generar` | `{ "preparacionId": "guid" }` |
| `POST /api/documentos/lotes/{id}/filas/{fila}/confirmar` | `{ "preparacionId": "guid" }` |
| `POST /api/documentos/{id}/reemision/confirmar` | `{ "idempotencia": "guid", "preparacionId": "guid" }` |

DTOs usan `JsonUnmappedMemberHandling.Disallow`: PDF/Base64/folio/QR/firma/HTML extra dan 400 sanitizado con correlationId. No hay endpoint legacy ni flag que acepte PDF cliente. Si Chromium falla se devuelve 503/504, jamás se vuelve al modo cliente. Los consumidores Web, lotes, reemisión/sustitución y scripts de regresión se actualizaron; los casos de ataque mantienen PDF arbitrario deliberadamente para comprobar su rechazo.

La preparación devuelve diseño para preview autorizado, pero al confirmar se relee el JSON de la publicación desde storage privado y se resuelven de nuevo los recursos y bindings de firmantes. Se revalidan actor, expiración, publicación activa, institución/tipo y versiones de firmas. Las variables capturadas por el usuario se normalizan en preparación; folio/número/QR/institución/siglas/tipo se resuelven exclusivamente desde datos del servidor. La fecha dinámica conserva la semántica anterior de variable registrada y normalizada. No se altera FolioSecuencia.

Firmas y sellos provienen de Firma/Recurso y bindings; imágenes/fondos/logos normales incrustados proceden del JSON privado publicado. No se publica una firma ni una ruta física para Chromium. El PDF conserva DocumentoFirma exacto y registra prospectivamente motor, versión, operación y duración en `Bitacora: DocumentoRenderizadoServidor`. No se atribuye motor a documentos viejos y no se necesita columna ni migración nueva.

## Controles de seguridad y recursos

- Página constante, JSON como argumento de datos a función fija; no HTML o JavaScript arbitrario, ni `eval` de datos.
- Contexto offline, service workers prohibidos, todas las rutas de red abortadas; CSP interna sin connect/base/form, imágenes únicamente `data:`, fuentes externas prohibidas. No hay dependencia de Internet durante render.
- JSON rechaza HTTP/HTTPS/file como fuente de imagen, SVG, tipos desconocidos, claves prototype, fuentes no admitidas, excesiva profundidad/nodos/objetos y dimensiones fuera de rango. Recursos privados se leen antes del render por storage controlado, con reglas existentes de traversal/enlaces.
- Sandbox de Chromium explícitamente activo; sin argumentos de desactivación ni endpoint general. Entorno del proceso restringido a variables necesarias del SO, no credenciales de la aplicación. Ejecutar con cuenta de servicio de mínimo privilegio: no se afirma que sandbox sustituya ACL o aislamiento del host.
- Imágenes nuevas tienen límites de bytes/formatos y comprobación superficial existente; el renderer comprueba dimensiones de imagen antes de exportar (8192 por lado/16 megapíxeles). No es antivirus ni defensa absoluta contra un decoder malicioso; mantener Chromium actualizado y dimensionar memoria.
- Resultado propio validado: cabecera, techo de 25 MiB configurable, EOF/xref básico, una página y dimensiones contra publicación. SHA-256 sobre los bytes propios, comprobado de nuevo al descargar. No se acepta PDF externo, pero el parser básico no es una firma criptográfica ni parser general.

### Fuentes

Inventario real de plantillas: **Arial y Times New Roman**. Allowlist configurable, detección de fuentes instaladas en el browser mediante métricas, error explícito si falta cualquiera; no sustitución silenciosa. No se copiaron fuentes comerciales al repo. Linux necesita fuentes autorizadas con métricas equivalentes y golden tests; no asumir que una sustitución Liberation/Noto es idéntica. Variantes/pesos o tipografías futuras requieren validación/licencia y nueva comparación visual.

## Concurrencia, timeout, fallos e idempotencia

Configuración por defecto: `Rendering:MaxConcurrency=2`, `MaxQueue=20`, `TimeoutSeconds=30`, `QueueTimeoutSeconds=30`; límites validados al inicio. Semáforo compartido por proceso, contexto por trabajo, limpieza al terminar/fallar/abortar. Comandos de Playwright que terminen tarde después de cancelar también cierran su browser/contexto. Browser desconectado se relanza en el siguiente trabajo. Cola llena devuelve 503; deadline de render 504; no se confirma un documento a medias.

La comprobación readiness usa un píxel, no PDF, cache de 30 segundos, y respeta la capacidad del mismo semáforo. `/health/ready` solo muestra Healthy/Unhealthy y requiere además BD/migraciones/storage/keyring; `/Configuracion/Diagnostico`, solo Admin, muestra motor/versión/disponibilidad/actividad/cola/límites/promedio/máximo, sin paths ni argumentos. Métricas son por proceso, se reinician con la API, no persistencia de monitoreo completa. Logs sanitizados contienen operación/correlación/duración/resultado, no folio/token/imagen/datos personales/PDF.

El núcleo existente conserva transacción y rollback de Recurso/Documento/Emisión/Firmas/lote/relación/estado. Sustitución no cancela el original hasta confirmar el nuevo dentro de la misma transacción. Fallos previos a storage no crean PDF; si falla después, cleanup existente retira pending/promovido de esa operación. El intervalo entre promoción y commit ante caída abrupta sigue siendo un riesgo operativo de reconciliación de archivos finales, no se implementó borrado indiscriminado.

Individual: lease por preparación, fallo permite repetir mientras no expire y éxito devuelve el mismo ID (cache 8 horas). **Preparaciones y cache individuales siguen en memoria y no sobreviven reinicio**; preparación perdida debe repetirse. No prometer exactamente-una-vez del reenvío de una operación individual tras reinicio: responde no encontrada, nunca genera con un ID perdido. Lotes y ReemisionSolicitud siguen persistiendo preparación/resultado en MySQL y recuperan/replay según expiración/estado. Folios reservados que fallan/expiran dejan huecos; no se reutilizan.

Excel utiliza exactamente el mismo renderer; el navegador solo orquesta prepare/confirm/progreso. **La pestaña debe permanecer abierta para avanzar filas**; no se implementó generación desatendida ni cola durable nueva. Pausa/reanudación, idempotencia y ZIP mantienen estado existente. No se amplían límites de 5 MiB/100 filas.

Los bloqueos canónicos existentes de catálogos/firmantes se conservan durante la transacción y pueden serializar emisiones de una misma publicación. Límite del renderer es por proceso, no global entre múltiples instancias. Optimizar duración de locks/cola durable/distributed limits queda pendiente antes de escalar.

## Respaldo y comprobación de historial

Respaldo previo conjunto, fuera de repo: `C:\Users\Jorge\Documents\SistemaDocumentos\RespaldosBD\pre-render-pdf-server_20260929_1900`: SQL, App_Data completo, Data Protection keys y baseline con SHA. Baseline verificado: **38 documentos, 38 emisiones, 168 datos, 27 firmas documentales, 64 recursos**, nueve usuarios. Se conserva el respaldo anterior de producción y los demás backups.

Se restauró ese SQL únicamente en `sistema_documentos_pre_renderer_qa_20260929` para comparar filas históricas; jamás sobre la base activa. Las 38 filas Documento y todas sus EmisionDocumento/DocumentoDato/DocumentoFirma permanecen idénticas. Los 64 recursos originales coinciden byte por byte con backup, SHA, Uri y longitud en MySQL. No se regeneró PDF histórico.

## Pruebas realizadas

Evidencia privada externa: `C:\Users\Jorge\Documents\SistemaDocumentos\Verificaciones\2026-09-29-renderer`. PDFs, ZIP, JSON de diseños/preparaciones, QR/tokens, screenshots y logs no entran a Git.

| Prueba | Resultado |
|---|---|
| Individual y Web Identity | PDF server-side, registros/SHA/QR/código correctos; Web envía solo preparación incluso con función de PDF cliente deshabilitada |
| Manipulación | PDF, folio, QR, firma y HTML extras 400; mismos conteos; actor ajeno 404 y roles 401/403 |
| Compleja y formatos | Carta/A4 vertical/horizontal; texto Arial/Times, variables, imagen/logo, fondo, rotación/escala, formas, tabla, encabezado/pie agrupados, firma/sello/QR |
| Fidelidad visual | Referencia cliente y oficial rasterizados a 144 dpi; mismas dimensiones/una página; RMS=0 en los cuatro formatos revisados visualmente |
| Fixture QA | Primera fixture tenía origen central Fabric 7 y cortes de texto en ambos motores. Se corrigió solo la fixture a origen de esquina y se crearon muestras nuevas; ningún PDF emitido fue reescrito |
| Excel | Cinco filas, cinco PDFs server-side, folios/QR distintos, firma, validación pública y ZIP; no lote de 100 |
| Concurrencia API | Diez confirmaciones simultáneas, sin folios/QR duplicados ni cruces. Locks canónicos serializaron esa publicación (peak renderer 1) |
| Capacidad aislada | Diez trabajos sin BD: peak 2, respetando MaxConcurrency=2; cierre del propio browser y recuperación correctos |
| Reemisión | Nuevo documento y replay de confirmación doble devuelve mismo ID; PDF del origen intacto |
| Sustitución/fallos | Motor inexistente 503 y timeout 504: sin filas parciales, original vigente. Reinicio/recuperación confirma y entonces cancela, replay mismo ID |
| Red/fuentes/JSON | HTTP/HTTPS/file bloqueados; tipos/prototype/SVG/fuentes no permitidas rechazados; fuente ausente 409 explícito |
| QR | 29 PDFs decodificados: 27 nuevos QA y dos históricos con QR; token coincide con Emisión y consulta pública devuelve su folio/estado |
| Regresión | Cuentas/auditoría 183; ciclo de vida 64; lotes/roles 56; catálogos/UI 57; operación 107; persistencia Usuarios 19; editor completo, móvil, reinicio, modales, Excel preview, logout y rutas sin errores JS |
| Cierre Web y Production | 24 controles finales: URL QR anónima, código por Enter y botón, PDF/confirmación por rol, auditoría y diagnóstico sanitizado. Production simulada sobre copia restaurada: 45 controles, expiración/BD/storage/proxy/rate limiting sin nueva emisión |
| Build/EF | Solución completa cero errores/cero advertencias; nueve migraciones aplicadas, modelo sin diferencias, ninguna nueva migración |
| Dependencias | Auditoría NuGet directa/transitiva de solución sin vulnerabilidades reportadas por fuentes consultadas |

Métricas API (19 renders del ejercicio de cuatro formatos/lote/concurrencia): promedio **1377.18 ms**, máximo **1617.95 ms**; cero fallos en ese proceso. Primer render individual: **1523.87 ms**. Dos fallos deliberados de integración y recuperación comprobados separadamente. Métricas del harness aislado de dos slots están en `renderer-unit-result.json`; no son un SLA ni benchmark de Production. Se crearon **27 documentos QA acotados**, incluyendo cuatro muestras de fidelidad corregidas; total activo esperado 65, los 38 previos intactos. No se eliminan QA ni backups automáticamente.

## Límites y cierre

- Linux/despliegue real, browser fijado bajo políticas del host, permisos/memoria/soporte y fuentes requieren validación del operador.
- PDF rasterizado no es texto seleccionable/accesible ni firma documental criptográfica; preview local no es PDF oficial.
- Individual no durable; lotes requieren pestaña abierta; trabajos en vuelo no se reanudan solos después de reinicio. Reintentar según preparación persistida y expiración.
- Reconciliación de archivos ante apagado abrupto y escalado de locks/concurrencia siguen pendientes.
- `localhost` solo valida desde la misma laptop; no se cambió PublicBaseUrl a IP/túnel/dominio ni se alteraron URLs históricas.
- No despliegue, cloud, móvil, MFA, correo, SSO, e.firma ni main. Único push de esta ejecución: fase anterior hasta 64e5f6a. Commits de renderer solo locales en develop, esperando revisión.
