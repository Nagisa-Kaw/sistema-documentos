# Editor de Oficios y texto enriquecido

## Auditoría inicial (antes de esta fase)

Base: `fd3b13fd046717003a5510c08935facf0df347a4`, develop publicado y limpio.

| Requisito | Estado inicial | Evidencia |
| --- | --- | --- |
| Texto multilínea, tipografía, variables | Parcial | Fabric Textbox/IText y AutoFit; sin párrafos semánticos |
| Párrafos, listas, enlaces, rich text | No cumple | DesignJson solo contiene objetos de canvas |
| Membrete, firma, sello, QR | Parcial | Elementos visuales y FirmanteDesignResolver institucional |
| Carta/A4/Oficio/custom y orientación | Cumple | DocumentoLayout compartido |
| Paginación automática | No cumple | Renderer y sobre PDF de una página |
| Versiones/publicación/inmutabilidad | Cumple | PlantillaVersion y publicación existente |
| PDF oficial, lotes, permisos, auditoría | Cumple | IDocumentPdfRenderer, worker persistente, Identity/Bitácora |

## Decisión de arquitectura

Modalidad explícita `editorMode: "oficio-v1"` dentro del mismo DesignJson. Ausencia del campo conserva el editor visual histórico; nunca se infiere por nombre/tipo documental. Quill 2.0.3 (BSD-3-Clause), bundle local, produce Delta de documento (solo inserciones), no HTML canónico. El servidor valida una lista cerrada de propiedades y formatos. Los valores dinámicos son texto, nunca HTML. No hay imagen inline ni HTML arbitrario.

Un módulo DOM compartido construye párrafos/listas y páginas para preview y Chromium oficial. Se reutilizan dimensiones de DocumentoLayout, servicio Chromium, aislamiento/red bloqueada/sandbox/concurrencia/timeout, datos canónicos, FolioSecuencia, variables, firmas, lotes y storage. PDF textual multipágina usa impresión de Chromium dentro de la misma implementación IDocumentPdfRenderer; el modo visual sigue intacto. No se requiere migración.

## Validación de la fase

Implementada y validada localmente el **5 de octubre de 2026**, sobre develop.
Sin push, PR, ramas nuevas ni modificaciones a main. La verificación inicial
local/remota coincidió con el SHA base indicado arriba. Las evidencias privadas
permanecen fuera del repo, en `Documents/SistemaDocumentos/Verificaciones/2026-10-02-oficios`
(carpeta iniciada el 2 de octubre; cierre de QA el 5).

Baseline principal: **65 documentos / 99 recursos**; baseline anterior de QA:
**1211 documentos / 1220 recursos**. Comparación de filas históricas y de bytes/SHA
de todos sus recursos: intactos. Las diez emisiones nuevas de esta fase se hicieron
solamente en `sistema_documentos_lotes_qa_20260929` con Storage/keys QA aislados:
tres individuales de 1/2/5 páginas, cinco en lote y dos sucesores de lifecycle.
El manifiesto externo permite repetir las pruebas sin emitir nuevamente.

## Uso y estructura documental

Desde Plantillas se puede elegir **Diseño visual** o **Oficio / texto enriquecido**.
`/Plantillas/Oficios` abre la modalidad textual; al abrir una versión se redirige
al editor que declara su JSON. El sidebar conserva Plantillas y el mismo estilo
institucional. No se alteró `plantillas-editor.js` ni se migraron diseños históricos.

El panel de estructura permite configurar página/orientación/márgenes/fuente,
membrete, logo de la versión institucional, número de oficio, lugar/fecha,
destinatario/cargo/institución, asunto, cierre, firmante/sello, pie y QR.
Los campos de texto pueden quedar vacíos o contener variables. El firmante es
opcional: se selecciona una firma institucional existente, no se crea desde aquí.

Toolbar: negrita, cursiva, subrayado, alineación, viñetas/numeración, limpieza de
formato, interlineado, espacio antes/después, enlace, variable, deshacer/rehacer
y salto manual. Los párrafos se crean/dividen/unen y pueden moverse con selección,
cortar/pegar del editor. El espaciado se guarda como número de puntos en Delta y
se aplica como CSS `pt`; incluye prueba de valores no cero y round trip. Se conserva
el historial propio de Quill, separado del canvas visual.

Guardar usa la API/versión existente; Nueva versión y Publicar mantienen las reglas
anteriores de inmutabilidad. Hay guardado explícito de borrador local y exportación/
importación JSON, con clave local separada del editor visual. No se añadió
autoguardado remoto ni una segunda representación HTML del cuerpo.

## Modelo canónico, variables y persistencia

DesignJson conserva `pageWidth`, `pageHeight`, `format` y `canvas`, más:

```json
{
  "editorMode": "oficio-v1",
  "oficio": {
    "fields": { "destinatario": "{{NOMBRE}}", "numero": "Oficio {{NUMERO_DOCUMENTO}}" },
    "body": { "ops": [{ "insert": "Estimado {{NOMBRE}}:\n" }] },
    "margins": { "top": 36, "bottom": 36, "left": 54, "right": 54 },
    "fontFamily": "Arial", "fontSize": 11, "lineHeight": 1.5,
    "headerMode": "all", "footerMode": "all", "showLogo": false, "showQr": true
  }
}
```

Ejemplo abreviado de las propiedades nuevas, no un diseño completo importable.
Delta es documento de inserciones: texto y un embed fijo `pageBreak`; no admite
operaciones retain/delete persistidas, HTML, fórmulas, video o imágenes inline.
El formato de párrafo va en su salto de línea. El canvas de Oficios solo admite
grupos de referencia `firmante` y una imagen `institutionLogo`, no figuras libres
que se ignorarían al imprimir.

Las variables libres usan **Variable + PlantillaVariable** y el resolver existente.
Al crear/asociar una versión se registran las claves nuevas como texto, dentro de
la transacción; al publicar se verifica que estén asociadas. Las variables
canónicas no dependen del navegador: FECHA, FOLIO, NUMERO_DOCUMENTO, QR,
INSTITUCION, SIGLAS_INSTITUCION y TIPO_DOCUMENTO mantienen el flujo actual.
No hay NUMERO_OFICIO ni un contador alternativo. Una variable no puede dividirse
entre dos runs con formato diferente; se rechaza con explicación.

## Preview y PDF oficial

Un único módulo `oficio-layout.js` crea DOM fijo por páginas para preview y renderer.
Utiliza `DocumentoLayout` para tamaños/pt/mm y `textContent` para cada texto.
La preview obtiene recursos canónicos mediante el endpoint autorizado:

`POST /api/plantillas/preview-oficio`

Recibe diseño, versión institucional y valores de ejemplo. Es Administrador/
Diseñador, no anónimo. Resuelve logo/firma privados; reemplaza número/folio por
VISTA PREVIA y QR por una URL de ejemplo. No reserva folios ni crea Documento,
EmisionDocumento, PDF oficial o Recurso: conteos y secuencia se compararon antes/
después. No constituye un endpoint público de render HTML arbitrario.

La emisión sigue preparando datos en servidor y confirma con **solo preparacionId**.
El mismo `IDocumentPdfRenderer` / `ChromiumDocumentPdfRenderer` detecta el modo:

| Modo | Salida oficial | Infraestructura |
| --- | --- | --- |
| Visual histórico | Fabric/jsPDF, una página | Sin cambiar su renderer visual |
| oficio-v1 | DOM estructurado + impresión PDF nativa Chromium, multipágina | Mismo browser/contextos, control de capacidad, storage y confirmación |

Motor auditado para Oficios: `Chromium/OficioDOM`; versión
`server-v3 / oficio-v1 / layout-v1 / Playwright 1.63.0`. Se conservan los enlaces
HTTP(S) como anotaciones PDF clicables; imprimirlos no solicita su destino.
El sobre PDF verifica estructura, magic, tamaño, cada MediaBox y número de páginas.
El límite por defecto para llamadas visuales sigue siendo **una página**; el modo
canónico Oficio permite hasta 60. No se relajó el rechazo de JavaScript, Launch,
EmbeddedFile, Encrypt, AcroForm ni límites de recorrido de objetos.

Generación individual, worker de lotes, reemisión y sustitución reutilizan el mismo
servicio. El cliente no decide bytes, folio, QR ni firma oficial. Reintentar confirma
la misma emisión; el original se cancela en sustitución únicamente después de la
confirmación del nuevo. Históricos no se regeneran.

## Recursos, firma, membrete y paginación

Logo: `InstitucionVersion.LogoRecurso`, leído de storage privado. Se elimina cualquier
logo proporcionado por el diseño al resolver y se utiliza la referencia institucional.
Firma/sello/nombre/cargo: `FirmanteDesignResolver`, Firma/Recurso y PlantillaFirmante.
`DocumentoFirma` conserva el historial aplicado, junto al PDF/SHA de esa emisión.
No se añadieron endpoints públicos de firma ni rutas físicas en el JSON/API.

La UI ofrece un firmante fijo; el layout puede representar los grupos institucionales
del JSON. No se agregó gestión visual de varios firmantes ni composición libre de
firmas en el cuerpo textual.

Paginación automática: los párrafos que caben se mantienen completos; un párrafo
mayor que el espacio de una página se divide conservando runs y caracteres, con
medición DOM. No se recorta a una página. El bloque cierre + firma se mantiene junto;
si no cabe pasa completo a la siguiente. Si es mayor que una página falla con 400,
no lo corta. También hay saltos manuales.

Membrete: primera página o todas. Pie/QR: primera, última o todas. El pie conserva
espacio reservado incluso en páginas donde está oculto, para no cambiar los cortes
de forma circular. No hay un algoritmo completo de viudas/huérfanas como Word;
un párrafo largo dividido puede dejar una línea en el borde.

Carta **215.9 × 279.4 mm**, A4 **210 × 297 mm**, Oficio **216 × 340 mm** (no Legal),
custom y orientación reutilizan dimensiones existentes. El editor trabaja sobre
ancho físico del cuerpo; en móvil se apilan paneles y el área de escritura puede
desplazarse horizontalmente, sin overflow de toda la página. Preview es la autoridad
de cortes de página: el cuerpo de Quill no simula un documento Word completo.

## Sanitización, límites y permisos

El servidor valida una lista cerrada de propiedades, tipos y valores en Delta.
Se rechazan HTML activo/embeds/atributos desconocidos, JS/file/data URLs y CSS libre.
Una cadena con `<script>` o `<img onerror>` es **texto literal**, incluso en variables,
no HTML. Las URLs admitidas son únicamente HTTP/HTTPS sin credenciales ni controles.

Pegado: HTML se analiza en un template separado/inert, se retiran elementos activos,
imágenes, SVG, handlers y atributos; se reconstruyen solo formatos admitidos antes
de convertir a Delta. Se probó HTML sintético estilo Word y texto con ñ/acentos,
no una sesión real de Microsoft Word ni una importación .docx.
El exportador HTML usado por clipboard fue sustituido por un serializador DOM fijo
de la aplicación. No se persiste su HTML ni se usan exports HTML como render oficial.

No se añadió unsafe-eval, CDN, fuentes remotas ni CSS remoto. El render bloquea HTTP,
HTTPS y file requests; recursos de imagen entran internamente como data URLs
controlados. Se mantiene sandbox y no se añadió `--no-sandbox`. La CSP pública
no se amplió; el host interno conserva la política restringida anterior.

| Límite | Valor |
| --- | --- |
| DesignJson global | 15 MB configurable existente |
| Importación JSON local / request diseño preview | 1 MB |
| Texto cuerpo / operaciones Delta / párrafos | 100000 caracteres / 4000 ops / 2000 |
| Campos documentales | 2000 caracteres cada uno |
| Links | 200, máximo 2000 caracteres, HTTP(S) |
| Ejemplos preview | 200 valores, claves ≤80, valor ≤2000; diseño resuelto vuelve a validarse |
| Páginas Oficio | 60, no probadas como SLA |
| Márgenes / fuente / interlineado / spacing | 18–144 pt / 8–24 pt / 1–2 / 0–36 pt |
| Renderer por defecto | MaxConcurrency 2; MaxQueue 20; timeout/espera 30 s |
| Exportación PNG/JPG existente | Máximo 10 páginas por defecto; multipágina entrega ZIP |

Fuentes admitidas en esta modalidad: Arial / Times New Roman. Se verifican disponibles
antes de imprimir; una ausencia es 409, sin sustituir silenciosamente una fuente.
Se probaron ambas en renders nativos concurrentes. No se distribuyen fuentes
comerciales. Linux/browser reproducible y derechos/instalación de fuentes en el
servidor real siguen pendientes. QA usa Chrome instalado configurado exclusivamente
en User Secrets: se mantiene documentado el `spawn UNKNOWN` del browser descargado.

Matriz existente: Administrador/Diseñador editan/publican/preview; Emisor/Administrador
generan; Consulta consulta. Las funciones documentales públicas siguen siendo
validación/login, no generación ni PDF por ID; liveness técnico conserva su política
anterior y no se abre un endpoint de render anónimo.
Preview de Emisor/Consulta da 403, anónimo 401. Generación de Diseñador/Consulta da
403, anónimo 401; Emisor autorizado. No se creó una política paralela.

## Dependencias y riesgos abiertos

Quill **2.0.3**, licencia **BSD-3-Clause**, release oficial de Slab; JS 209274 bytes y
Snow CSS 24606 bytes, locales, con LICENSE/avisos de distribución y de terceros.
Integridad SHA-512 del tarball npm y comparación exacta de los cuatro assets:
correctas. No hay nuevas dependencias NuGet. Documentación primaria:
[release](https://github.com/slab/quill/releases/tag/v2.0.3),
[Delta](https://quilljs.com/docs/delta),
[PDF Chromium](https://playwright.dev/dotnet/docs/api/class-page#page-pdf).

**La auditoría frontend NO está libre de avisos.** Consulta OSV del 5 de octubre:

| Paquete revisado | Avisos | Alcance/decisión |
| --- | --- | --- |
| Quill 2.0.3 | GHSA-v3m3-f69x-jf25 / CVE-2025-15056 | Export HTML de formula/video. No hay versión corregida indicada; formatos excluidos en UI/servidor y clipboard usa serializer propio. Mitigación de aplicación, no parche upstream. |
| lodash-es 4.17.21 mínimo declarado | GHSA-f23m-r3pf-42rh, GHSA-xxjr-mmjv-4gpg, GHSA-r5fr-rjxr-66jc | unset/omit/template. Fuentes Quill inspeccionadas importan cloneDeep/isEqual/merge, no esas funciones. Esta inspección reduce alcance observado, NO prueba ausencia general ni produce un SBOM resuelto. |
| eventemitter3 5.0.1, parchment 3.0.0, quill-delta 5.1.0 | Ninguno devuelto para esos mínimos | No son la afirmación de versiones transitivas exactas del bundle. |

El tarball no trae lock resuelto del build transitivo. Antes de publicación/producción
debe revisarse este riesgo y la conveniencia de un bundle reproducible con dependencias
actualizadas; no se ocultó el hallazgo ni se declaró "cero vulnerabilidades".
No se reciben opciones Quill/Lodash ni rutas de prototipo del usuario. Las versiones
mínimas se revisan como aproximación, no como inventario exacto.

Referencias del hallazgo:
[Quill](https://github.com/advisories/GHSA-v3m3-f69x-jf25),
[investigador](https://fluidattacks.com/advisories/diomedes),
[lodash unset/omit](https://github.com/advisories/GHSA-f23m-r3pf-42rh),
[lodash template](https://github.com/advisories/GHSA-r5fr-rjxr-66jc),
[aviso anterior](https://github.com/advisories/GHSA-xxjr-mmjv-4gpg).
NuGet directo/transitivo: no se reportaron paquetes vulnerables en la auditoría actual
de los once proyectos. No equivale a una auditoría de seguridad completa.

## Resultados capturados

| Prueba | Resultado |
| --- | --- |
| Renderer Oficios / validación estricta | 41 checks; 11 PDFs externos; 5 renders simultáneos, pico 2; Arial/TNR; 61 páginas y membrete excesivo rechazados |
| Renderer compartido | 29 checks; crash/recuperación, ausencia 503, timeout 504, fuente ausente 409, SSRF/file/SVG/proto |
| Integración Web/API | Última repetición 33 checks; tres individuales y lote de cinco ya persistidos, sin recrearlos; UI/clipboard/spacing/cuatro alineaciones/mode/roles/exports |
| Persistencia tras reinicio | 156 checks; diez emisiones QA, PDF/SHA/datos/firmas/QR/manual, guardar/reabrir borrador, versión publicada intacta, lifecycle, búsqueda/dashboard |
| Preview | Once casos, márgenes/bordes/páginas; first/all/last comprobados; sin emisiones ni folios |
| QR físico | 10/10 URLs decodificadas desde PDF y comparadas con token canónico en QA; pública/manual y Vigente/Cancelado/Revocado |
| Fidelidad | 17 páginas first/last comparadas DOM/PDF a 96 DPI, sin OCR; revisión visual de páginas/membrete/firma/sello/QR/formatos |
| Legacy visual | Tres diseños, raster pixel a pixel idéntico antes/después; DesignJson/históricos preservados |
| Exportaciones | PDF individual, ZIP cinco PDFs, combinado diez páginas, PNG/JPG multipágina con dos imágenes cada uno, CSV folios/XLSX |
| Regresión principal | 65 checks, 14 pantallas/editor, login/logout, cuentas/auditoría/catálogos/roles, búsqueda/dashboard, exports/QR/health/diagnóstico; sin nuevas emisiones |
| Build / EF / JS | Solución completa 0 errores y 0 advertencias; sin diferencias de modelo ni migración nueva; sintaxis JS comprobada |

En Oficios la comparación NO afirma identidad de píxeles: ClearType del browser y
antialiasing Poppler difieren. Delta medio RGB bruto máximo 11.57/255; comparación
gris suavizada 1 px por debajo de 7/255, más revisión visual. No se exige identidad
binaria de dos PDFs ni se usó OCR. La identidad exacta es de las tres muestras
visuales históricas y de los hashes/bytes históricos, no de preview contra PDF textual.

Se corrigieron durante QA un desbordamiento inicial de párrafos largos, espacio
posterior cero, comunicación Playwright de resultado de paginación y unidades CSS
del espaciado. Las capturas se esperan después del cierre del backdrop del modal:
una transición de captura no se confundió con una falla visual persistente.
Windows tuvo rechazos intermitentes de sockets MySQL **10013**: pruebas fallidas y
salidas se conservaron fuera del repo y se repitieron hasta éxito. El helper solo
reintenta SELECT de QA, no escrituras, y registra el número de reintentos. No se
cambiaron credenciales, firewall ni seguridad de MySQL para esconder el fallo.

## Rendimiento local, sin SLA

Última muestra en esta laptop (Chromium nativo, casos sintéticos sin persistencia):

| Caso | Páginas | Tiempo de render |
| --- | --- | --- |
| Apertura Web editor + API lista | — | 542 ms |
| Una página, primer render/browser frío | 1 | 2.30 s |
| Dos páginas | 2 | 0.82 s |
| Cinco páginas | 5 | 0.85 s |
| Veinte páginas sintéticas | 20 | 0.91 s |
| 500 palabras | 2 | 0.79 s |
| 2000 palabras | 5 | 1.06 s |
| 5000 palabras | 12 | 1.29 s |

La medición excluye creación/transacción de documento; no representa throughput
de producción. Promedio del renderer observado 1.19 s, máximo 2.30 s; pico 2 con
cinco solicitudes concurrentes. No se midió CPU/RAM dedicada de esta fase ni se
repitió volumen 1000. Los cortes dependen de papel/márgenes/tipografía/contenido.

## Matriz final del requerimiento

| Requisito | Estado / prueba |
| --- | --- |
| Párrafos | Probado: Delta, división automática de párrafo largo, texto con acentos |
| Negrita | Probado: UI y PDF |
| Cursiva | Probado: JSON y PDF |
| Subrayado | Probado: JSON y PDF |
| Listas | Probado: viñetas |
| Numeración | Probado: consecutiva simple |
| Alineación | Probado: formatos permitidos y DOM |
| Justificado | Probado: UI/500–5000 palabras/PDF |
| Interlineado | Probado: 1–2 y persistencia |
| Espacio antes/después | Probado: pt, valores cero y no cero, round trip |
| Links | Probado: HTTP(S) clicable PDF; javascript/data/file rechazados |
| Variables dinámicas | Probado: libres/canónicas/XSS literal/catálogo |
| Membrete | Probado: logo privado + first/all |
| Número de oficio | Probado: NUMERO_DOCUMENTO/folio existente |
| Lugar/fecha | Probado: campo/variable |
| Destinatario | Probado: individual/lote |
| Cargo | Probado: campo + variable libre CARGO_DESTINATARIO |
| Asunto | Probado: API/borrador/recarga |
| Cuerpo | Probado: largo, multilínea y formato |
| Cierre | Probado: keep together |
| Firmante | Probado: referencia institucional, historial DocumentoFirma |
| Firma | Probado: recursos privados y PDF |
| Sello | Probado: transparencia/recurso canónico/preview/PDF |
| Pie | Probado: first/last/all, QR y márgenes |
| Multipágina | Probado: oficiales 1/2/5; sintético 20 y hasta 5000 palabras |
| PDF server-side | Probado: mismo IDocumentPdfRenderer, sin bytes cliente |

## Límites restantes y fuera de alcance

No es Word completo: no tablas ni imágenes inline en el cuerpo, esquemas multinivel,
importación .docx, campos arbitrarios/HTML, diagramación libre de firma ni algoritmo
estricto de viudas/huérfanas. Las tablas/figuras/capas/imágenes libres siguen en el
editor visual. No se habilitaron automáticamente embeds peligrosos de Quill.

Browser reproducible/Linux/fuentes y avisos frontend permanecen como riesgo de
revisión antes de publicación/producción. No se distribuyen browser binaries ni
fuentes comerciales. Localhost solo valida desde la misma computadora.

No se modificaron main, históricos ni migraciones; App_Data, PDFs, QA, keys, backups,
tokens, capturas y credenciales quedan fuera de Git. Se detiene aquí: sin push,
clonado/rollback, cambios masivos de firma, backups programados, instalación,
móvil, despliegue, MFA, correo o SSO.

## Repetir QA local

`tests/Oficios` contiene helpers y casos sintéticos, no PDFs/Excel/tokens/credenciales.
Requiere User Secrets locales, BD/Storage QA existentes, Chrome configurado, módulo
Playwright de desarrollo y Python/Poppler para inspección. Usar una carpeta de
evidencia **fuera del repo** y preservar el manifiesto para no repetir emisiones.

Orden: build; fixtures; workbook; unit; integration; persistence (reinicia los
procesos); preview; visual; baseline y regresión; dependency/security. Los scripts
detienen solo los procesos API/Web/browser que iniciaron. `dependency.cjs` usa red
solo para auditoría pública; el renderer de documentos sigue completamente offline.
