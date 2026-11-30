# Generación masiva persistente — auditoría y arquitectura

## Antes de la refactorización

En `64f5d9c`, `lotes-documentos.js` recorría cada fila y pedía preparar/confirmar.
El PDF ya era server-side (Chromium/Fabric/jsPDF); el navegador todavía era el
coordinador. Cerrar la pestaña detenía nuevas filas. Importaciones en memoria,
30 minutos, XLSX hasta 100 filas; Lote/LoteDetalle persistían valores,
preparación y DocumentoId. No había lease ni worker. Los endpoints de fila
bloqueaban todo el lote y el ZIP completo se construía en MemoryStream.

## Ahora

Excel → importar y mapear → validar todas las filas → persistir lote → iniciar
→ BackgroundService reclama filas en MySQL → preparación canónica →
IDocumentPdfRenderer → transacción Documento/Datos/Emisión/Firmas/Recurso/fila.
La Web consulta progreso cada 3 segundos y no procesa filas. La API tiene que
seguir encendida; no se depende de que Web MVC o la pestaña estén abiertas.

### Persistencia, estados y control

- Lote: Preparado, Procesando, Pausado, Completado,
  CompletadoConErrores, Fallido, Cancelado.
- Fila: Pendiente, Procesando, Exitoso, Invalido, Fallido, Cancelado.
  Se conservan nombres históricos en vez de inventar eventos anteriores.
- Intentos, inicio/fin UTC, token de reserva, lease, próximo intento, error
  sanitizado y reintentabilidad se guardan en MySQL.
- `FOR UPDATE SKIP LOCKED` asigna una fila y token en una transacción corta;
  la confirmación mantiene lock de esa fila durante la emisión oficial.
  Expirar un lease no permite robar una transacción en curso. Otra instancia
  recupera reservas vencidas. DocumentoId y los índices únicos arbitran replay.
- Pausa evita nuevas filas. Una emisión ya iniciada termina con seguridad.
  Cancelación del lote no borra/revoca documentos ya emitidos; filas aún no
  iniciadas quedan canceladas. No se reabre un lote cancelado.
- Fallos temporales (429/503/504 y excepciones operativas) tienen backoff
  acotado y máximo de intentos automáticos; errores de autorización,
  configuración/publicación/firma requieren corregir la causa, no retry ciego.
- Cuenta/rol del propietario se revalida desde Identity en el worker. No se
  almacenan cookies ni credenciales del usuario para ejecutar el lote.
- Round-robin por última asignación del lote, límites de filas/lotes por
  proceso y límite separado del renderer. No hay RabbitMQ/Redis ni cola solo
  en memoria. Una réplica adicional tiene sus propios límites de renderer;
  despliegue multiinstancia exige dimensionar el total, no asumir límite global.
- Shutdown deja de reclamar y permite 20 segundos de drenaje. Corte abrupto:
  rollback de transacción y recuperación tras lease (180 segundos por defecto).
  Barrido finaliza lotes si el proceso murió después del commit de última fila.
- Preparación persistida expirada se renueva; no se reutilizan peligrosamente
  folios ya reservados. Huecos son aceptables. Históricos no se regeneran.
- Migración pausa explícitamente los lotes antiguos incompletos en estado
  Procesando. No los encola sin decisión del propietario; no inventa eventos ni
  fechas de inicio/fin. Lotes terminados/documentos/recursos permanecen intactos.

### Contratos

`POST /api/documentos/lotes/{id}/iniciar|pausar|reanudar|cancelar|reintentar`
y `GET /api/documentos/lotes/{id}/estado?pagina=N`.
GET del lote también admite página. Resumen completo y filas de 25 por defecto,
hasta 100 por petición. Importación devuelve encabezados, conteos y muestra;
preview valida todas las filas, devuelve 25 por página. Los endpoints antiguos
preparar/confirmar/fallar fila responden 410: no queda un segundo coordinador
cliente autorizado a avanzar filas. Errores HTTP y ownership se conservan.

`POST /api/documentos/lotes/preview-documento?fila=N` resuelve una muestra
autorizada de la publicación y sus firmantes sin reservar folio/token ni crear
Documento/Recurso. La Web usa el renderer cliente solo para esta muestra con
folio `VISTA PREVIA`; los bytes oficiales nunca se reciben del navegador.

### Archivos y ZIP

- XLSX: ClosedXML 0.105.1, macros/vínculos externos rechazados, zip expandido
  limitado a 32 MB, fórmulas no calculadas y reportadas como error.
- XLS BIFF: ExcelDataReader 3.9.0, MIT, solo lectura y sin Office. Verificación
  de cabecera CFB real antes de leer; XLSX renombrado XLS se rechaza. XLS lee
  valores almacenados/cacheados, no evalúa fórmulas ni sigue enlaces externos.
  A diferencia de XLSX, no distingue todas las fórmulas de valores cacheados:
  se recomienda pegar valores antes de importar. No es un motor de macros.
- CSV: deseable pendiente; no se implementó un parser incompleto.
- 5 MB, 10 hojas, 50 columnas, 2,000 filas por hoja por defecto,
  texto acotado a 1,000,000 caracteres, 2,000 por celda. Encabezados no vacíos
  y únicos tras normalizar acentos/separadores. Importación temporaria acotada
  (3 por usuario, 30 globales); no se conserva Excel original ejecutable.
- Lote registra nombre sanitizado, tamaño y SHA-256 del archivo; los valores
  normalizados quedan en filas. Históricos tienen metadata null honestamente.
- ZIP solo al terminar (incluido cancelado, una vez terminadas filas en vuelo).
  Incluye éxitos; no se presenta como completo si hubo errores. Hasta 1 GB.
  Se comprime un PDF a la vez en archivo privado aleatorio DeleteOnClose;
  no se mantienen todos los PDFs/ZIP en memoria. Un apagado abrupto puede dejar
  temporal residual: revisar `.temporary/lotes` durante mantenimiento privado.

### Configuración

`Lotes:MaxRows` (1000–10000, defecto 2000), `MaxConcurrentRows` (1–4,
defecto 2), `MaxConcurrentLots` (1–4, defecto 2), `PollSeconds` (2–30,
defecto 3), `LeaseSeconds` (120–900, defecto 180), `MaxAttempts` (1–5,
defecto 3), `WorkerEnabled` (defecto true). Mantener filas del worker ≤
capacidad del renderer. `Rendering` sigue controlando timeout y cola de PDF.

### Dependencias y reproducibilidad

[ExcelDataReader 3.9.0](https://www.nuget.org/packages/ExcelDataReader/3.9.0)
soporta .NET 8+/Standard 2.0 (API .NET 10 compatible), Windows/Linux, sin Office.
[Licencia MIT](https://github.com/ExcelDataReader/ExcelDataReader/blob/master/LICENSE).
QA XLSX usa el runtime de artefactos; XLS real usa xlwt 1.3.0 únicamente en
dependencias QA fuera del repo/runtime, nunca en la aplicación.
Instalación reproducible de Chromium sigue PAUSADA: QA utiliza Chrome instalado
configurado en User Secrets. No se añade no-sandbox ni ruta hardcodeada.

## Evidencia QA

Resultados capturados el 29–30 de septiembre de 2026 (hora local/UTC). Base
`sistema_documentos_lotes_qa_20260929` creada
con migraciones actuales, cuatro cuentas/roles y catálogos mínimos sintéticos.
Storage y claves QA fuera de repo y separados de `sistema_documentos`.
Baseline principal: 65 documentos, 99 recursos; hashes antes de cambios.

| Requisito | Evidencia ejecutada |
|---|---|
| 10 documentos | Probado, 10/10 sin duplicados; cierre de pestaña |
| 50 documentos | Probado, 50/50; Web detenida y API continúa |
| 100 documentos | Probado, 100/100; pausa estable y reanudación |
| 1,000+ documentos | Umbral de 1,000 probado: 1,000/1,000 oficiales; máximo configurado 2,000. No se probó un lote mayor de 1,000 |
| XLSX | Probado en los cuatro volúmenes |
| XLS real | BIFF8 real, 5/5; encabezados, mapeo y preview Web |
| CSV | Deseable pendiente |
| Progreso | Persistido y consultado; 25 resultados por página, 40 páginas en lote 1,000 |
| Detener/pausar | Pausa sin avance después de drenar, reanuda; cancelar conserva emitidos y omite pendientes |
| Errores por fila | Mixto: 2 válidas emitidas / 4 inválidas; nombre, vacío, fecha, número y booleano; mapeo obligatorio faltante |
| No duplicados | Doble creación/inicio, replay, dos lotes y dos instancias; 1,000 enlaces/folios/tokens/recursos distintos |
| Doble clic Web / dos sesiones | Clic doble real: una creación, cero requests de fila desde cliente y 5 documentos únicos; dos contextos autenticados independientes consultan el mismo resultado |
| Cerrar pestaña | Probado; servidor continuó y mismo lote se consulta después |
| Web detenido | Probado; API/worker continuaron |
| API reiniciada | Corte abrupto durante lote 1,000, recuperación de reservas y finalización sin duplicados |
| Reintento | Renderer inexistente: 5 errores temporales sin Documento/Recurso/Firma parcial; restaurar + retry = 5/5; inválidos permanentes no reintentan |
| ZIP | 1,000 entradas únicas, integridad del archivo comprobada; incremental privado |

### Mediciones (laptop, no SLA)

| Volumen | Generados | Duración observada |
|---|---:|---:|
| 10 | 10 | 191.519 s |
| 50 | 50 | 283.534 s |
| 100 | 100 | 178.265 s |
| 1,000 | 1,000 | 1,874.284 s (31 min 14 s) |

10 incluye recuperación de una ejecución QA interrumpida y espera del lease;
50 incluye detener Web y reinicio para comprobar el ajuste de locks compartidos
de firmantes; 100 incluye pausa deliberada. El lote 1,000 incluye reinicio abrupto
de API y pruebas concurrentes de otros lotes/réplica. No son benchmarks limpios
ni estimaciones de capacidad de producción. Antes de las pruebas válidas se
corrigió una URI no canónica en el seed sintético QA: ese primer lote falló
sin emitir documentos; quedó conservado y no se presenta como prueba exitosa.

- Lote 1,000: **32.01 documentos/minuto**, cero errores, 1,000 Documento,
  1,000 EmisionDocumento, 7,000 DocumentoDato, 1,000 DocumentoFirma y
  1,000 Recursos PDF; 1,000 folios/tokens/recursos distintos.
- Duración de render de esos 1,000, tomada de auditoría por documento:
  promedio **3,290.04 ms**, máximo **8,593.64 ms**. Pico renderer **2** por
  proceso; la prueba de réplica utilizó un slot adicional en otra instancia.
- 75 muestras del proceso API: working set máximo **380.09 MiB**, pico
  reportado **380.14 MiB**; CPU acumulada máxima observada **148.92 s**.
  No incluyen procesos Chromium, Web, MySQL ni toda la laptop; no se midió
  porcentaje de CPU del equipo ni pico global agregado.
- Validación automática de **todos** los 1,000 PDF: `%PDF`, tamaño, recurso,
  SHA-256, una página Carta 612 × 792 pt. ZIP: 1,000 entradas y CRC correcto.
- **20 QR físicos** decodificados de páginas rasterizadas, distribuidos desde
  primero hasta último; coincidencia exacta con token canónico y consulta pública
  válida después de reiniciar API/Web. Sin OCR. Código manual y PDF autorizado
  comprobados. Primera/última página inspeccionadas visualmente.
- Web: preview XLS de fila no cambia Documento/Recurso/DocumentoFirma ni
  FolioSecuencia; paginación de resultados 25/40, sin errores JS y sin overflow
  horizontal a 390 px. Capturas revisadas tras terminar transiciones del sidebar.
- Seguridad: anónimo 401; Diseñador/Consulta 403; Emisor y Administrador pueden
  crear/consultar sus lotes; incluso Administrador recibe 404 en lote ajeno,
  según ownership vigente. PDF no anónimo. Coordinador antiguo 410.
- Archivos corruptos, XLSX renombrado XLS, >5 MB, >2,000 filas, encabezados
  vacíos/duplicados se rechazan 400. Hoja solo de encabezados no emite. XLS no
  evalúa fórmulas; la detección exhaustiva de fórmulas BIFF sigue limitada.
  Lector OOXML sin hojas rechazado en test directo; 14 comprobaciones de
  importación/validación sin modificar MySQL.
- Auditoría de importación, inicio, pausa, reanudación, cancelación, final y
  reintento verificada sin un evento administrativo por cada fila.
- Regresión completa capturada: usuarios/cambio de contraseña/auditoría,
  catálogos/editor/firmantes, lifecycle, Excel/permisos, operación, reinicio y
  persistencia. Base principal permanece en **65 documentos y 99 recursos**;
  recursos comparados byte por byte y metadatos/hash idénticos al backup.
  Los **5 lotes históricos y sus 24 filas** conservan sus conteos y documentos;
  no se crean lotes QA en la base principal.
- Build de la solución: **0 errores, 0 advertencias**; EF sin cambios pendientes
  de modelo. Migración `20260930030053_AddLotesBackground` aplicada localmente
  y en QA; no altera Identity ni elimina documentos/recursos/firmas.

Evidencia fuera del repositorio:
`C:\Users\Jorge\Documents\SistemaDocumentos\Verificaciones\2026-09-29-lotes-background`.
Resultados: `background-result.json`, `volume-metrics.json`,
`pdf-volume-result.json`, `controls-result.json`, `replica-result.json`,
`errors-result.json`, `retry-result.json`, `final-ui-result.json`,
`main-pages-result.json`, `regression-result.json`, `history-result.json`.
`double-click-result.json` registra doble clic y dos sesiones sin duplicados.
`repo-audit-result.json` confirma ausencia de valores sensibles reales en cambios
y artefactos QA/binarios; App_Data ignorada y main intacto.
Manifiestos privados/QR/PDF/ZIP no se versionan. Backup SQL + App_Data + claves en
`C:\Users\Jorge\Documents\SistemaDocumentos\RespaldosBD\pre-lotes-background_20260929`.

### Límites reales y recuperación

- CSV deseable pendiente. 1,000 probados; 2,000 configurados, no probados con
  una emisión completa. Alzas hasta 10,000 requieren dimensionar y repetir QA.
- La API debe estar encendida. El proceso no continúa durante un apagado;
  recupera al arrancar. La importación aún sin convertir en lote permanece en
  memoria 30 minutos y no sobrevive reinicio. El lote persistido sí.
  Si la pestaña se cierra entre crear el lote y solicitar inicio, queda Preparado:
  volver a Mis lotes e iniciar/reanudar, sin volver a importar ni duplicarlo.
- Falta un límite de concurrencia global entre réplicas; claim/locks evitan
  duplicados, pero los límites de worker/renderer son por proceso.
- Se conserva la ventana preexistente del almacenamiento: corte abrupto entre
  promoción del PDF y commit DB puede dejar un archivo final sin referencia.
  No se confirmó ningún Documento parcial en pruebas; no se implementó GC de
  archivos finales huérfanos. Temporales ZIP de un corte requieren mantenimiento.
- Arranque en frío: liveness puede responder antes de que el probe del renderer
  termine. Esperar readiness 200 antes de aceptar tráfico; bajo carga de QA se
  observó un primer login MVC agotando su timeout de 10 s. Se revalidó el flujo
  después de readiness, no se oculta ese límite operativo.
- Playwright descargado conserva el límite previo `spawn UNKNOWN` en esta
  laptop; QA usa Chrome instalado por User Secrets, sandbox conservado. No se
  retoma instalación reproducible ni se declara listo el despliegue Linux.

Ningún resultado de volumen se ejecuta en la base principal. No se declara SLA.
