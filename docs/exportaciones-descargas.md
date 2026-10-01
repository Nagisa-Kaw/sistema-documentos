# Exportaciones y descargas documentales

## Estado y alcance

Implementado y validado localmente el **1 de octubre de 2026**, directamente
sobre `develop`, desde `ea7eb52802fbd5a2e0ebce7369efcc1e9c61b014`.
Esta fase **no tiene autorización de push**. No cambia `main`, no crea ramas,
PR, documentos, emisiones, folios ni migraciones. Instalación reproducible y
despliegue siguen fuera de alcance.

El **PDF oficial persistido es canónico**. PNG/JPG, combinado, CSV y XLSX son
derivados/auxiliares. No resuelven otra vez la plantilla, institución, firma,
folio o QR y nunca invocan generación/reemisión. El hash oficial no cambia.

## Auditoría del flujo anterior y arquitectura actual

Antes existían PDF individual autorizado con comprobación de tamaño/SHA-256
y ZIP de lote construido dentro de LotesController. El renderer oficial
Chromium/Fabric/jsPDF ya residía en servidor; no sirve para reconstruir una
exportación histórica. Buscador y detalle enlazaban solamente al PDF.

Ahora `DocumentExportService` centraliza los derivados. Reutiliza
`DocumentosService.GetPdfAsync` y `DocumentoStorage.GetExisting`, las políticas
vigentes y el almacenamiento privado endurecido. El ZIP anterior delega en ese
servicio sin cambiar su URL. No se modifica el renderer oficial.

```
Usuario autorizado -> documento/lote permitido -> snapshot histórico
 -> PDF oficial existente + tamaño/SHA verificados
 -> importación de páginas / rasterización / copia incremental
 -> temporal privado -> respuesta attachment -> eliminación al cerrar stream
```

CSV/XLSX consultan filas y datos históricos, no recursos PDF. Snapshot
RepeatableRead: orden `LoteDetalle.Fila`, luego Id; valores emitidos de
DocumentoDato y referencias históricas reutilizadas de ConsultaDocumentalService.
Para filas no emitidas se conserva resultado y entrada original permitida.

## Endpoints y permisos

Todos los endpoints siguientes son privados y autenticados. Se conserva
exactamente la matriz existente; no se crea un host de render público.

| GET | Resultado | Política |
| --- | --- | --- |
| `/api/documentos/{id}/pdf` | PDF oficial, ruta anterior intacta | CanViewDocuments |
| `/api/documentos/{id}/png` | PNG; ZIP si varias páginas | CanViewDocuments |
| `/api/documentos/{id}/jpg` | JPEG; ZIP si varias páginas | CanViewDocuments |
| `/api/documentos/lotes/{id}/pdfs.zip` | ZIP de PDF oficiales | CanIssueDocuments + propietario |
| `/api/documentos/lotes/{id}/pdf-combinado` | Páginas oficiales combinadas | CanIssueDocuments + propietario |
| `/api/documentos/lotes/{id}/folios` | CSV UTF-8 | CanIssueDocuments + propietario |
| `/api/documentos/lotes/{id}/reporte-excel` | XLSX | CanIssueDocuments + propietario |

Administrador/Emisor/Consulta pueden descargar documentos según CanViewDocuments;
Diseñador recibe 403 y anónimo 401. Para lotes solamente Administrador/Emisor,
**y también el Administrador debe ser propietario**: lote ajeno sigue dando 404.
No se amplían permisos de Consulta ni de Diseñador. IDs manipulados no dan rutas
libres, URLs de firmas o recursos arbitrarios. `X-Export-Documents` y
`X-Export-Pages` describen el artefacto, no IDs o tokens internos adicionales.

MIME: application/pdf, application/zip, image/png, image/jpeg,
text/csv; charset=utf-8 y
application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.
Disposition attachment con nombre sanitizado. Exportaciones nuevas y ZIP usan
no-store. El PDF individual conserva sus controles anteriores.

## PDF combinado y ZIP

- Combinado: PDFsharp importa **todas las páginas** de cada PDF oficial, sin
  redibujar plantillas. Orden determinista por fila original. Dimensiones,
  orientación, firma y QR provienen del PDF histórico.
- Incluye solamente documentos confirmados existentes. Si faltan filas se
  añade `-parcial` al archivo y la UI muestra emitidos/total. Puede descargarse
  durante el proceso como snapshot, nunca como promesa de lote completo.
- ZIP: copia un PDF/stream por turno, CompressionLevel.Fastest. Se permite al
  terminar o cancelar, con cero filas Procesando. Cancelación del lote no
  elimina los PDF emitidos; el ZIP parcial también se identifica como tal.
- Lote sin PDF confirmado: 409 para ZIP/combinado; CSV y XLSX todavía informan
  todas las filas. PDF faltante: 404. Tamaño/hash alterado: 409 y advertencia
  sanitizada en log. No se entrega silenciosamente una salida incompleta.
- PDFsharp mantiene un modelo de documentos en memoria: **el merge no es
  streaming puro**. No existe List<byte[]> de mil PDF, pero el consumo crece
  con el tamaño de entrada. Se acota páginas, bytes y concurrencia.

## Listado de folios y Excel

CSV con BOM UTF-8, campos siempre entrecomillados, comillas duplicadas,
acentos/comas/saltos conservados. Columnas: Fila, Folio, Nombre, DocumentoId,
Estado documental, Resultado de fila. Filas sin emisión no inventan folio.
Texto que podría comenzar una fórmula (=,+,-,@, espacios iniciales, tab/CR)
lleva prefijo apostrofe; no se implementa mediante Split(',').

ClosedXML genera dos hojas: **Resumen** y **Documentos**. Resumen muestra lote,
estado, plantilla/versión, institución/tipo históricos, cuenta emisora, fecha
UTC, totales, emitidos, errores, cancelados y alcance. Documentos contiene fila,
folio, beneficiario, tipo, institución, firmantes históricos, emisión UTC,
estado documental, resultado, aviso de error, DocumentoId, lote y variables
escalares de la plantilla. Números y fechas son celdas tipadas; datos externos
se asignan como texto, nunca FormulaA1, con IncludeQuotePrefix.

Máximo 50 variables adicionales; excluye QR, FOLIO, NUMERO_DOCUMENTO y campos
institucionales ya resueltos. No exporta imágenes, rutas físicas, hashes, tokens
QR, firmas binarias, claves o cookies. Filtros, encabezado institucional oscuro
y fila/columnas identificadoras congeladas.

El error del reporte es un **aviso genérico sanitizado** cuando existe error;
el detalle autorizado permanece en resultados del lote. Es una decisión para
no convertir mensajes libres en filtración de paths/datos técnicos. No se
añade hoja de errores redundante ni se reevalúan datos históricos.

## PNG/JPG desde el PDF oficial

PDF.js se ejecuta en un contexto Chromium privado para rasterizar los bytes
oficiales. No carga JSON de diseño, Fabric ni HTML/JS enviado por el usuario.
150 DPI fijos; página blanca, JPEG calidad 0.92. Una página produce imagen;
varias producen ZIP con `folio-pagina-001.png/jpg`, sin descartar páginas.

Browser reutilizable independiente del renderer oficial; contexto aislado por
exportación, sandbox activo, offline, service workers bloqueados y descargas
deshabilitadas. Solo se satisfacen desde memoria/disco controlado los requests
al origen lógico `https://pdf-export.invalid/`: PDF verificado y assets vendorizados
exactos. Ese nombre **no es un servidor ni endpoint público**. HTTP/HTTPS/file
restantes se abortan; no hay salida a Internet. CSP restringida; evaluación de
PDF deshabilitada (`isEvalSupported:false`), XFA/wasm desactivados.

Assets PDF.js y fuentes estándar libres se copian al output/publish desde
RenderingAssets/pdfjs. No se incluyeron fuentes comerciales, paquetes nativos
de canvas Node, binarios de browser, instaladores ni mapas JS .map.

Se hereda exclusivamente Rendering:ExecutablePath de configuración administrativa.
La ruta Chrome usada en QA sigue solo en User Secrets. **Se conserva el límite
anterior: Chromium descargado de Playwright dio spawn UNKNOWN en esta laptop;
QA utilizó Chrome instalado, con sandbox, sin hardcodear paths y sin --no-sandbox.
La comprobación reproducible del browser del servidor/Linux sigue pendiente.**

## Límites, temporales, auditoría y errores

Sección `Exportaciones`, defaults y rangos validados:

| Opción | Default | Rango |
| --- | ---: | ---: |
| MaxConcurrency | 1 | 1–2 |
| TimeoutSeconds | 180 | 1–600 |
| MaxRows | 2000 | 1000–10000 |
| MaxCombinedPages | 2000 | 1000–10000 |
| MaxCombinedInputMb | 512 | 1–512 |
| MaxArchiveMb | 1024 | 1–1024 |
| MaxImagePages | 10 | 1–20 |
| MaxPagePixels | 12000000 | 1000000–20000000 |

Capacidad global de preparación por proceso; ocupado -> 429, sin cola en RAM.
Rate limit 30 solicitudes/minuto por IP en exportaciones, QueueLimit=0.
No añade infraestructura, cache permanente o tabla de exportaciones. El slot
se libera al terminar preparación: la transferencia HTTP posterior sigue con
stream a disco, sin retener el conjunto en un buffer del frontend.

Temporales GUID CreateNew/FileShare.None en `.temporary/exportaciones` bajo
Storage privado, nunca wwwroot. ResourceStorage verifica traversal/reparse
points antes/después de crear directorios; FileOptions.DeleteOnClose y cleanup
en fallos/desconexión. Recolector elimina solo nuestros GUID .tmp huérfanos
de más de 24h. No borra recursos finales ni backups.

Un evento Bitacora `ExportacionPreparada` por artefacto exitosamente construido;
**no afirma que el cliente terminó la descarga**. Log de formato, referencia,
duración/bytes/error tipo, sin PDF, firma, tokens o datos completos. Cancelación
cliente conserva oficiales; timeout -> 504; browser/conversión o IO temporal
no disponible -> 503; PDF ilegible -> 409; límites -> 400. No stack traces/paths
en respuesta.

Timeout es cooperativo. PDFsharp.Save/ClosedXML.SaveAs son síncronos: no pueden
interrumpirse en medio de su llamada; se revisa cancelación antes/después y se
elimina salida. No se promete preempción instantánea ni límite duro de RAM.
No se llenó físicamente el disco para simular falta de espacio.

## Dependencias y auditoría

- **PDFsharp 6.2.4**, MIT, paquete .NET multiplataforma; solo importación/merge,
  sin render GDI/WPF. [Paquete oficial](https://www.nuget.org/packages/PDFsharp/6.2.4).
- **PDF.js / pdfjs-dist 5.4.624**, Apache-2.0, distribución oficial npm para
  browser; módulos, cmaps y fuentes estándar locales con sus avisos.
  [Proyecto oficial](https://mozilla.github.io/pdf.js/).
- Fuentes estándar redistribuidas por PDF.js: aviso Foxit/PDFium tipo BSD y
  Liberation bajo SIL OFL 1.1; LICENSE_FOXIT/LICENSE_LIBERATION incluidos.
- Reutiliza ClosedXML 0.105.1 (MIT) y Microsoft.Playwright 1.63.0 (Apache-2.0),
  sin cambiar esas dependencias ni instalar otro Chromium.

1 de octubre: auditoría NuGet directa/transitiva sin vulnerabilidades reportadas;
consulta al registro npm de advisories para pdfjs-dist 5.4.624 devuelve cero
advisories aplicables. Esto no garantiza ausencia absoluta/futura de fallos.
La distribución npm se verificó con su SHA-512 publicado; 189 assets copiados
se compararon byte por byte contra el archivo oficial. .gitattributes conserva
sus bytes/licencias sin normalizar saltos de línea al clonar.

## Pruebas y evidencia local

Todos los outputs/capturas/JSON privados quedan fuera del repositorio, en la
carpeta local de verificaciones `2026-10-01-exportaciones`. Las referencias
privadas de QA contienen datos para comprobar folios/QR; nunca se versionan.
Los scripts sin datos reales están en tests/Exportaciones. No se subió archivo.

**Volumen reutilizado**: `sistema_documentos_lotes_qa_20260929`, Storage/keys QA
existentes aislados. No se emitió otro lote ni otro documento. Baseline principal:
65 Documento/99 Recurso; QA: 1199 Documento/1201 Recurso. Se comparan filas de
Documento, EmisionDocumento, DocumentoDato, DocumentoFirma, Recurso, Lote,
LoteDetalle, FolioSecuencia, DocumentoEstadoHistorial y DocumentoRelacion, además
de los bytes/SHA de todos los recursos. Se permiten solo eventos de auditoría,
validación pública y acceso Identity derivados de las consultas autorizadas.

| Escenario | Evidencia |
| --- | --- |
| PDF individual | Auth/MIME/cabecera/hash; enlace anterior conservado |
| Lotes 10, 100 y 1000 | ZIP + combinado + CSV + XLSX reales |
| Combinado 1000 | 1000 páginas; primera, intermedia y última rasterizadas/QR |
| ZIP 1000 | 1000 entradas; SHA de cada entrada idéntico al PDF oficial |
| CSV/XLSX 1000 | 1000 filas/folios únicos; orden/valores contra MySQL |
| Cancelado 10 filas/2 emitidos | PDF/ZIP parciales, reportes de las 10 filas |
| ConErrores 6 filas/2 emitidos | PDF/ZIP de 2; reportes de 6 con resultado |
| Excel | ClosedXML reabre 2 hojas, tipos/fechas/headers, datos y cero fórmulas |
| Formula injection | =1+1, +SUM(A1:A2), @TEST, -1+2 permanecen texto |
| UTF-8/CSV | María, comillas/comas/newline preservados al releer |
| PNG/JPG | Carta/A4 vertical/horizontal; fondo, logo, rotación, formas, tabla, firma, sello y QR; 150 DPI |
| Multipágina | Rasterizador genera 2 páginas PNG/JPG + ZIP en fixture fuera de BD |
| Cancelado/revocado histórico | PNG/JPG sin marcas retroactivas; estado público sigue invalidado |
| Permisos | Admin/Emisor/Consulta/Diseñador/anónimo; dueño/ajeno/ID inexistente |
| Concurrencia | Emisor + Administrador: 200+429, reintento 200; sin mezclar temporales |
| Interrupción | Abort tras crear temporal; directorio queda vacío |
| Chromium ausente | 503 controlado, PDF individual continúa 200 |
| Timeout | 1s QA -> 504; temporales limpiados |
| SHA alterado / faltante | Solo copia Storage QA: 409 / 404, sin paths ni cambios originales |

57 comprobaciones HTTP iniciales; 25 bordes/UI; 11 fallos/integridad;
56 inspecciones .NET de PDF/ZIP/Excel; 103 comprobaciones visuales/QR/CSV;
inspección adicional de 4 documentos
complejos históricos (8 imágenes), sin emitir de nuevo.
**31 decodificaciones físicas QR** sobre combinado/imágenes/multipágina y
documentos cancelados/revocados. El combinado coincide píxel a píxel con sus
originales en las muestras primera/intermedia/última de cada lote inspeccionado.
Orden/folios de CSV y XLSX comparados contra DB; no OCR.

Imágenes vs Poppler (ambos rasterizan el mismo PDF): PNG RMSE 18.96 y error
absoluto medio 2.55/255; JPG RMSE 18.96 y media 2.64/255. Píxeles con diferencia
>8/255: 2.74% PNG /3.22% JPG. Diferencias de remuestreo/antialias de bordes y
compresión JPEG; no se declara igualdad de píxeles. Inspección visual del texto,
firma, posiciones y QR aprobada; dimensiones y URL QR iguales al oficial.
Las cuatro muestras complejas Carta/A4/ambas orientaciones conservaron tamaño,
fondo, figuras/rotación, tabla, firma, sello, encabezado/pie y URL QR.
Excel nativo abrió el reporte sin reparación y mostró encabezados/hojas/filas
correctamente; no se guardaron cambios. El render auxiliar de importación de
Artifact Tool no conserva el relleno de headers: no se utilizó como evidencia
de fidelidad del archivo original.

### Mediciones (laptop, no SLA)

| Exportación | Tiempo observado | Bytes de salida |
| --- | ---: | ---: |
| Combinado 10 | 0.629 s | 1940607 |
| ZIP 10 | 0.495 s | 1699689 |
| Combinado 1000 | 6.349 s | 194990452 |
| ZIP 1000 | 8.943 s | 171426410 |
| Excel 1000 | 1.342 s | 84085 |
| Folios 1000 | 0.532 s | 77161 |
| PNG individual (browser arranque) | 3.115 s | 198298 |
| JPG individual (browser reutilizado) | 1.406 s | 120045 |

Pico acumulado WorkingSet API .NET: ~546 MiB tras combinado, ~556 MiB en toda
la secuencia. **No incluye** Chromium, Node de QA ni total del equipo; no es
memoria incremental de una sola operación. Imágenes se repitieron después de
corregir una fila de píxeles por redondeo flotante; esos timings son la corrida
inicial, no un benchmark de la última imagen. CPU no se midió.

## Regresión, compilación y pendientes honestos

Regresión principal capturada: 65 comprobaciones, 14 pantallas y editor,
login/logout, password form, Usuarios/Auditoría, Plantillas/editor, catálogos,
Firmantes, Documentos/buscador/dashboard, Masiva, ZIP, historial/firma,
conflicto de cancelación ya realizada, datos de reemisión, QR/manual anónimos,
renderer ready/diagnóstico. Responsive desktop/390px y modales de descargas,
cero errores JS capturados. No se reejecutaron operaciones destructivas de
ciclo de vida ni cambios de contraseña/catálogos: smoke de lo existente.
Hubo un rechazo transitorio de conexión Windows 10013 y un timeout de login
Web con API no disponible en una corrida. Se repitieron las pruebas y se
capturaron resultados aprobados; no se alteraron firewall ni credenciales.

Build de solución: cero errores/cero advertencias. Modelo EF sin diferencias;
no se crea/aplica migración, última migración anterior permanece intacta.
Baseline final: datos/recursos históricos idénticos. App_Data, secretos,
backups, binarios browser y outputs QA siguen fuera de Git.

Pendientes: instalación reproducible del browser/Linux; probar en servidor
real recursos/RAM/IO/tiempos; falta de espacio físico no simulada; prueba
multipágina del motor/paquete sintético, no documento histórico multipágina
porque el dataset actual no lo tiene. Concurrencia con dos cuentas verifica
backpressure/reintento y seguridad por matriz/404; no permite dos lotes
pesados construirse simultáneamente con default capacidad 1.
Sin cache permanente, PDF combinado firmado criptográficamente, exportación
de imágenes de un lote entero, OCR o regeneración de documentos históricos.

## Matriz del requerimiento

PDF individual → probado. ZIP → probado. PDF combinado → probado.
Listado de folios → probado. Reporte Excel → probado. PDF → probado.
PNG → probado. JPG → probado.

Trabajo local, sin push. No se inicia otra fase.
