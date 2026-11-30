# Editor visual: cierre funcional

Fase local en `develop`, basada en `2ed61f70c59051eaafe0133fb7303b6392bb0609`. Sin publicación remota.

## Auditoría inicial (antes de cambiar código)

| Requisito | Estado inicial | Evidencia/alcance |
|---|---|---|
| Carta/A4, vertical/horizontal, zoom | Cumple | Presets 612 × 792 y 595.28 × 841.89 pt; viewport y PDF |
| Oficio / tamaño personalizado | No cumple | Solo dos presets; restore recalculaba la página y descartaba dimensiones importadas |
| Cuadrícula opcional | Parcial | Overlay CSS existente; espaciado fijo, sin snap a grid ni historial del toggle |
| Guías / snapping / alineación / distribución | Cumple | Centro, bordes y objetos; barra contextual |
| Drag, resize, rotate | Cumple | Fabric 7.4.0; restricciones de movimiento existentes |
| Texto: tamaño/color | Cumple | Controles y propiedades Fabric |
| Fuente, negrita, cursiva, subrayado, alineación | Parcial | Fabric serializa, pero faltan controles del editor |
| Interlineado / tracking / transformación | No cumple | Sin controles ni política compartida |
| AutoFit / mínimo / centrado dentro de caja | No cumple | Textos sin caja de ajuste explícita |
| Variables libres y automáticas | Cumple | Resolución canónica del servidor, marcadores libres |
| Imagen/fondo/logo/firma/sello/QR/figuras/tabla/header/footer | Cumple | Módulos institucionales y firmantes existentes |
| Capas/bloqueo/visibilidad/multiselección/grupos | Cumple | Datos por objeto; sincronización de selección |
| Undo/redo / duplicado / eliminación | Cumple | Snapshots y propiedades `data` |
| JSON / API / versiones / publicación inmutable | Cumple | Recursos privados; versiones publicadas no editables |
| Preview y PDF oficial server-side | Parcial | Renderer compartido existente; faltan reglas nuevas de layout de texto |

Los estados iniciales describen la auditoría de código, no sustituyen los resultados de las pruebas finales.

## Decisiones

- Oficio: **216 × 340 mm**, convención explícita para esta aplicación, no Legal (215.9 × 355.6 mm). No se encontró una medida del proyecto; referencia primaria: [HP México, tamaños compatibles](https://support.hp.com/mx-es/document/ish_5455647-5579559-16).
- Carta/A4 existentes no se redondean de nuevo. Personalizado usa mm y conversión `pt = mm × 72 / 25.4` a cuatro decimales.
- Configuración y tipografía nuevas opcionales en DesignJson, no columnas ni migración de BD.
- AutoFit y preview oficial comparten código JavaScript ejecutado también por Chromium; no segundo renderer ni PDF cliente oficial.
- QA documental fuera de la base principal. Baseline privado fuera de Git; no se regeneran PDF históricos.

## Resultados

Pruebas locales del 2 de octubre de 2026; Chrome instalado, sin descargar otro browser. No se ejecutó un lote de 1,000 ni se modificó la BD principal con documentos nuevos.

### Página y precisión física

| Formato QA | Tamaño canónico y MediaBox comprobado (pt) | Dimensiones físicas |
|---|---|---|
| Carta vertical | 612 × 792 | 215.9 × 279.4 mm |
| Carta horizontal | 792 × 612 | 279.4 × 215.9 mm |
| A4 vertical | 595.28 × 841.89 | A4 nominal 210 × 297 mm; redondeo histórico conservado |
| A4 horizontal | 841.89 × 595.28 | A4 nominal 297 × 210 mm; redondeo histórico conservado |
| Oficio vertical | 612.2835 × 963.7795 | 216 × 340 mm |
| Oficio horizontal | 963.7795 × 612.2835 | 340 × 216 mm |
| Personalizado QA | 510.2362 × 680.3150 | 180 × 240 mm |

Los siete PDF son de una página. MediaBox se comprobó con `pypdf`, tolerancia QA de 0.02 pt; se verificaron tanto el renderer directo como siete emisiones persistidas. La metadata de PlantillaVersion existente usa decimal(10,2): la guarda admite únicamente 0.01 pt de diferencia por redondeo respecto al JSON canónico. El renderer usa las dimensiones completas del JSON publicado, nunca una página aportada en la confirmación por el cliente. No se cambiaron columnas.

Personalizado: **25.4 a 705.55 mm** por lado (aproximadamente 72 a 2000 pt). Valores vacíos, cero, negativos, no numéricos, no finitos y excesivos se rechazan. Cambiar dimensiones manualmente selecciona Personalizado. Orientación invierte ancho/alto; no escala, mueve ni rota objetos/fondo. Se avisa de contenido fuera de la hoja sin borrarlo. El usuario debe ajustar explícitamente ese contenido.

### Cuadrícula y guías

`showGrid`, `gridSize` y `snapToGrid` son configuración del diseño. Grid de **5 a 100 pt**, default 24 pt, escala con zoom. Mostrarla y ajustar a ella son opciones independientes. El imán general habilita/deshabilita todo snapping. Los bordes/centros de hoja y elementos tienen prioridad; grid completa cada eje sin guía encontrada. Tolerancia existente de 8 píxeles, convertida por zoom. Los empates conservan el orden estable de candidatos.

Probado grid off/on, snap off/on, guía central con prioridad, zoom 50/100/150%; el overlay no es un objeto/capa y no aparece en preview ni PDF. Cambios de página/grid entran al historial. Doce ciclos de formato/grid conservan solo los dos canvas normales de Fabric; no es un análisis exhaustivo del heap.

### Tipografía y AutoFit

Se conservan tamaño/color existentes. Se añadieron controles agrupados para Arial/Times New Roman, negrita, cursiva, subrayado, alineación izquierda/centro/derecha/justificada, opacidad 0–1, interlineado 0.5–3, tracking −100 a 1000 milésimas de em y transformación Normal/MAYÚSCULAS/minúsculas. Tamaño base y mínimo: 1–160, mínimo nunca mayor que base. Caja opt-in: 1–2000 unidades locales por lado. Un objeto histórico no recibe estas reglas por abrirlo; el operador las activa al usar los nuevos controles.

`documento-layout.js` comparte validación, conversión de unidades, fuentes, transformación y medición. Lo usan editor, preview/exportación de diseño y el mismo Chromium oficial. Los nuevos textos son Textbox; IText histórico no se convierte masivamente. La conversión es local y explícita cuando se edita su tipografía nueva.

AutoFit usa el tamaño diseñado como máximo, mide wrap de Fabric y realiza **búsqueda binaria de 14 pasos**, redondeando hacia abajo a centésimas. Si ni el mínimo cabe, lo conserva, muestra overflow y no recorta/oculta el texto. No crece por encima de la base. Centro automático alinea horizontal y verticalmente dentro de la caja; no cambia coordenadas, dimensiones ni rotación. Multilínea y wrap siguen las métricas de Textbox. Un token/palabra de 100/250 caracteres sin espacios puede exceder el ancho al mínimo: se avisa y debe ampliarse la caja/revisarse el contenido.

La transformación afecta la presentación, no `sourceText`. `{{NOMBRE}}` y las demás variables libres/sistema siguen resolviéndose canónicamente en el servidor, también dentro del registro de layout. No hay HTML, `eval` ni `new Function` de valores del usuario.

| Nombre/caso | Base/mínimo | Resultado medido en caja 360 × 48 pt |
|---|---|---|
| ANA LÓPEZ | 36 / 10 | 36, cabe |
| MARÍA FERNANDA GARCÍA LÓPEZ | 36 / 10 | 21.66, cabe |
| JOSÉ ANTONIO DE LA PEÑA MUÑOZ HERNÁNDEZ RODRÍGUEZ | 36 / 10 | 19.66, cabe con wrap |
| Ñ; ÑANDÚ ÁLVAREZ | 36 / 10 | 36, cabe |
| 50 caracteres acentuados | 36 / 10 | Reduce, no baja del mínimo |
| 100/250 caracteres sin espacios | 36 / 10 | 10 y overflow explícito |
| Dos líneas | 36 / 10 | 19.66, cabe |
| `<script>…` / `<img onerror=…>` | 36 / 10 | Texto literal; no ejecución |

También se comprobaron valor vacío y 12 combinaciones de alineación/transformación con bold/italic/underline/color/rotación/lineHeight/charSpacing/opacidad y clonación. Los píxeles de la caja de nombre de cada uno de los cinco PDF de lote coinciden **exactamente** con su preview del algoritmo compartido (error medio 0), sin OCR. Los tamaños resultantes del lote fueron 36, 21.66, 19.66, 36 y 19.66, siempre en la misma caja y sin cambiar la plantilla publicada.

### Fuentes: política y límite

No se agregaron archivos de fuentes ni nuevas dependencias. Arial/Times New Roman son las opciones controladas. Para texto opt-in, detección por métricas y fallback explícito a `sans-serif`/`serif`, conservando la familia declarada en JSON y avisando en el editor. El algoritmo es compartido, pero las fuentes genéricas del sistema pueden variar entre Windows y Linux: **no se declara igualdad tipográfica entre plataformas no probadas**.

Para texto histórico sin layout, falta de fuente produce error controlado 409 en vez de sustitución silenciosa: instalar legalmente la fuente o revisar en una versión nueva. Readiness comprueba el motor, no exige una fuente que el diseño concreto no usa; los históricos se comprueban por objeto al renderizar. Antes de despliegue debe verificarse el conjunto de fuentes/browser del servidor. Edge no se probó; no se encontró en las rutas estándar y no se instaló.

### JSON, historial y API

Campos nuevos opcionales: `gridSize`, `snapToGrid` y `data.textLayout` con sourceText, base/minFontSize, boxWidth/Height, autoFit, autoCenter, textTransform, fontFamily y textAlign. LineHeight, charSpacing, opacity y demás propiedades siguen siendo Fabric. Defaults de JSON viejo: sin AutoFit/layout nuevo, grid no visible si ausente, snap-to-grid false; una configuración histórica existente se respeta.

Duplicado, selección múltiple, grupos/desgrupos y undo/redo conservan los datos. Reabrir usa dimensiones JSON, no recalcula presets ni cambia el fondo. Guardado local/API valida modelo y controles numéricos; la API también verifica tipos/rangos, texto ≤20,000 caracteres, anidación/cantidad acotadas. El mínimo mayor que la base bloquea guardado. Un diseño inválido se rechaza antes de sustituir el canvas. Una versión publicada sigue siendo inmutable (409), se trabaja en nueva versión.

### PDF oficial y correcciones encontradas

Se mantiene **IDocumentPdfRenderer → Chromium/Fabric/jsPDF**, datos canónicos, QR y firmante resueltos por servidor. Motor auditado en nuevas emisiones: `server-v2 / layout-v1`, Playwright 1.63.0 ya existente. El navegador envía únicamente preparacionId; una prueba Web reemplazó el render cliente con una función que lanza error y aun así emitió correctamente. No se agregaron endpoints de render general, fallback a PDF cliente, red/file/SSRF, ni `--no-sandbox`. Recursos privados, sandbox, límites, timeout y concurrencia siguen vigentes.

Se corrigió un falso positivo del validador previo: un PNG comprimido podía contener accidentalmente `/JS`. Ahora PDFsharp **ya existente** analiza nombres/objetos reales; mantiene rechazo de JavaScript/Launch/EmbeddedFile/Encrypt/AcroForm, una página, MediaBox y estructura. Se probó un PDF realmente activo rechazado (400) y el PDF inocuo que fallaba, aceptado. No se relaja la autoridad del servidor. Dimensiones JSON de tipo string/null/bool también dan 400, no excepción interna.

### Evidencias y regresión

- `tests/EditorCierre`: baseline por fila/hash, casos de layout, UI real y harness offline identificado, fixtures, emisión idempotente con manifiesto privado, reapertura y comparación raster.
- Siete renders directos y siete emisiones de papel, más **cinco** de lote background. BD **sistema_documentos_lotes_qa_20260929**, Storage/keys QA separados. Una plantilla QA nueva con siete versiones/publicaciones; no son plantillas institucionales definitivas.
- Emisión: 44 comprobaciones; reapertura tras reinicio API/Web: 73, incluidos Documento/Dato/Emisión/Firma/Recurso, SHA, 12 QR/códigos válidos anónimos y PDF protegido 401. roles: anónimo 401, Diseñador/Consulta 403, Emisor permitido en preparación.
- QR físico decodificado de los siete papeles y cinco PDF del lote; ZIP, PNG/JPG, combinado, reporte Excel y folios disponibles. No se publicaron tokens ni archivos QA en Git.
- UI de laptop 1440 × 1000 y pruebas Chrome de mouse real drag/resize/rotate, guías/grid, propiedades, capas, selección múltiple, grupos, duplicado, JSON, preview y elementos existentes (logo/fondo/firma/sello/QR/línea/figuras/tabla/header/footer). Harness offline separado: no reemplaza pruebas de Identity/API.
- Comparación raster de siete formatos: error medio máximo **0.583/255**, menos del 3% de píxeles sobre umbral; diferencia de antialias/redondeo, no igualdad de bytes PDF. Tres JSON históricos: raster **idéntico** antes/después.
- Baseline principal: **65 documentos/99 recursos**, todas sus filas históricas de Plantilla/Version/Publicación/Documento/Dato/Emisión/Firma/Recurso/Lote y archivos preservados. Baseline QA anterior **1199 documentos/1201 recursos**, también intacto; FolioSecuencia QA avanzó legítimamente con nuevas emisiones. Huecos de reservas fallidas no se reutilizan.
- Regresión general capturada: **65 comprobaciones, 14 pantallas y editor**, login/logout, cuentas, auditoría, catálogos, búsqueda, Dashboard, documentos/lotes/ZIP, QR/manual, historial, reemisión/datos, cancelación repetida 409, permisos/health/diagnóstico; sin nuevas emisiones principales. No se repitieron acciones destructivas de revocación/sustitución ni cambios reales de contraseña.
- Renderer: **29** comprobaciones, 10 renders concurrentes, pico 2, recuperación de su browser, no instalado 503, timeout 504 y fuente histórica faltante 409.
- Durante QA hubo fallos transitorios de TCP MySQL **10013**. No se cambió contraseña/firewall/seguridad; se conservaron fallos y repitieron las pruebas. La regresión final pasó con diagnóstico saludable al primer intento y **0 reintentos SQL**. El harness permite solo reintentos limitados de lectura y guarda intentos; no convierte un fallo en éxito ni modifica lógica de negocio.
- Solución: **0 errores/0 advertencias**. JS syntax comprobado. EF sin diferencias, **sin migración nueva**, última existente `20261001062826_AddConsultaEmisionesIndex`.

Evidencias privadas fuera del repo en Documents/SistemaDocumentos/Verificaciones/2026-10-02-editor. No son assets de la aplicación ni se suben. Los procesos API/Web/browser iniciados por los harness se cierran en finally.

### Matriz final

| Requisito | Resultado y alcance |
|---|---|
| Carta / A4 / Oficio | Probados vertical y horizontal, MediaBox y emisión QA |
| Personalizado | Probado 180 × 240 mm; límites inválidos rechazados |
| Orientación / cambio de página | Probado, contenido no escalado/movido; aviso fuera de hoja |
| Cuadrícula opcional / zoom | Probado off/on y 50/100/150%; no aparece en PDF |
| Snap-grid / guías | Probados independencia y prioridad del centro; snapping existente conservado |
| Drag/drop / resize / rotate | Existentes y probados con mouse real |
| Alineación / distribución | Existentes; alineación y agrupación en regresión, distribución horizontal/vertical probada con tres objetos |
| Fuente / tamaño / negrita / cursiva / subrayado / color | Probados; opciones controladas y fallback documentado |
| Alineación de texto / interlineado / tracking | Probados con serialización y renderer |
| Mayúsculas/minúsculas | Probadas, sourceText y variable original conservados |
| AutoFit / mínimo / centro automático | Probados corto/medio/largo/multilínea/overflow sin mover caja |
| Variables libres y automáticas | Probadas emisión/preview y fuentes canónicas; vacíos/texto largo |
| Capas / bloqueo / visibilidad / selección / grupos | Existentes y regresión; nuevas propiedades se conservan |
| Duplicado / eliminar / undo/redo | Existentes y probados; página/config y texto incluidos |
| Preview / PDF server-side | Probados físicamente y por raster; el cliente no decide bytes oficiales |
| Imagen/logo/fondo/firma/sello/QR/figuras/tabla/header/footer | Existentes y probados controles/JSON; firma y QR oficiales en emisiones |
| JSON antiguo / publicaciones | Tres muestras idénticas, archivos históricos intactos; publicación 409 |
| Individual / lote pequeño | Probados en QA aislada, siete + cinco, sin lote 1,000 |
| Seguridad / regresión / build / EF | Pruebas anteriores capturadas; ninguna nueva migración |

### Rendimiento y límites reales

Mediciones ilustrativas en esta laptop con 50 elementos AutoFit, no SLA: crear/ajustar/renderizar/serializar ~205 ms; abrir 180.7 ms; mover los 50 y dibujar 6.6 ms; tres zooms 2.4 ms; reaplicar AutoFit 90.1 ms; serializar 0.8 ms. No son latencias de red/MySQL ni estudio exhaustivo de memoria. El renderer continúa rasterizando la página dentro del PDF; no convierte texto en PDF seleccionable.

Persisten límites de fase anterior: Chromium descargado por Playwright dio `spawn UNKNOWN`; QA usa Chrome instalado configurado exclusivamente en User Secrets. Browser reproducible/Linux/fuentes del servidor siguen pendientes y **no se trabajó instalación reproducible**. Sin fuente histórica se falla explícitamente; la fidelidad del fallback genérico entre otros sistemas no fue comprobada. El contenido fuera de página debe corregirse antes de publicar una versión, pues el PDF recorta al área física real. AutoFit no garantiza cabida de cualquier texto al mínimo ni actúa como editor rich-text/Word.

Esta fase permanece local en develop. Sin push/PR/ramas nuevas/main, sin editor de Oficios ni siguiente fase.
