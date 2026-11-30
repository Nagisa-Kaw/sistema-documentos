# Generación masiva desde Excel — etapa funcional

> Actualización local 29 de septiembre de 2026: el flujo vigente es
> **background persistente**, PDF oficial server-side, XLSX y XLS real,
> límite configurable de 2,000 filas por hoja y progreso paginado. Cerrar la
> pestaña no detiene un lote iniciado. La API debe permanecer encendida.
> Arquitectura, configuración y evidencia nueva en
> [generacion-masiva-background.md](generacion-masiva-background.md).
> QA aislado completado: 10/50/100/1,000 oficiales, XLS BIFF real, recuperación,
> ZIP, 1,000 SHA y 20 QR físicos. CSV continúa como deseable pendiente.
> Las secciones siguientes conservan el historial de la primera fase; sus
> límites de 100 filas/XLSX y coordinación cliente **ya no son vigentes**.

Estado: funcional y probado localmente el 18–19 de septiembre de 2026 en
`feature/generacion-masiva-excel`, integrada mediante merge normal en `develop`
el 21 de septiembre de 2026 para su publicación autorizada en GitHub. Esto no
constituye un despliegue: API .NET 10, Web .NET 8 y MySQL siguen ejecutándose localmente.

## Decisión de arquitectura

Se eligió **C: procesamiento híbrido incremental**. La API interpreta Excel,
valida, conserva el lote, reserva folios y confirma cada emisión en MySQL. El
navegador renderiza un PDF por vez con el mismo Fabric.js/jsPDF/QR utilizado por
la emisión individual. `documento-renderer.js` es compartido por ambos flujos.

Reutilizar solamente el navegador sin persistir el trabajo no era suficiente
para recuperar una sesión interrumpida. Mover todo el render a servidor en esta
fase habría ampliado considerablemente el alcance y el riesgo de diferencias
visuales. El enfoque híbrido evita duplicar el motor y deja la autoridad de
folios, identidad y persistencia en la API.

No hay una solicitud HTTP que emita cien documentos de una vez. Se ejecuta por
fila: preparar → renderizar → confirmar → consultar avance. Cada confirmación
usa el núcleo de `DocumentosService` también utilizado por la emisión individual.
La pestaña debe permanecer abierta para avanzar. Pausar termina la fila actual;
recargar o reiniciar no pierde las filas confirmadas, pero requiere reanudar.
No se implementó un trabajador de renderizado en segundo plano.

## Biblioteca y límites de importación

- **ClosedXML 0.105.1**, licencia MIT. Referencias revisadas:
  [NuGet](https://www.nuget.org/packages/ClosedXML/0.105.1) y
  [licencia oficial](https://github.com/ClosedXML/ClosedXML/blob/develop/LICENSE).
- La revisión de dependencias transitivas no reportó vulnerabilidades conocidas
  en la fecha de la comprobación; no equivale a una garantía permanente.
- Solo `.xlsx`, hasta **5 MB**, 10 hojas, **100 filas de datos por hoja** y 50
  columnas. Se procesa una hoja seleccionada por lote. `.xls` debe convertirse.
- Primera fila como encabezado. Se conservan huecos entre filas con contenido;
  no se cuentan infinitas filas vacías al final de la hoja.
- Encabezados hasta 128 caracteres, celdas hasta 2,000 y contenido total de texto
  hasta 1,000,000 caracteres. ZIP interno hasta 32 MB descomprimidos/2,048 entradas.
- No admite macros, vínculos externos, archivos cifrados ni dañados. Las fórmulas
  y celdas de error se señalan como errores; no se calculan. Pegar valores primero.
- El archivo original no se guarda en disco ni se publica. Solo se conserva su
  lectura acotada en memoria: 30 minutos, máximo 3 importaciones por usuario y 30
  globales. Limpieza periódica cada minuto, al cancelar y al confirmar el lote.
- Un reinicio pierde importaciones aún no confirmadas; los lotes ya creados en
  MySQL sí pueden reanudarse sin volver a subir el Excel.

## Interfaz y flujo

Desde **Documentos → Generación masiva**, ruta `/Documentos/Masiva`:

1. Elegir una publicación activa y subir Excel.
2. Seleccionar hoja y revisar encabezados.
3. Mapear columnas a variables de la publicación.
4. Previsualizar valores originales, valores normalizados y errores por fila.
5. Corregir/cancelar o confirmar expresamente generar solo las válidas.
6. Consultar progreso, pausar, reanudar y reintentar fallos de renderizado.
7. Consultar resultados con nombre, fila, estado, folio, documento y PDF.
8. Descargar los PDF confirmados del lote en ZIP.

La vista conserva el estilo institucional, limita el alto de tablas y permite
desplazamiento horizontal dentro de ellas en móvil. Lista los últimos 20 lotes
propios y permite recuperar uno mediante `?lote=<guid>`.

### Mapeo y validación

Las sugerencias comparan nombres sin distinguir acentos, mayúsculas, espacios,
guiones ni guiones bajos. Coincidencias ambiguas no se asignan automáticamente.
El usuario puede corregir cualquier sugerencia. El mapeo usa índices de columna,
por lo que encabezados repetidos no sobrescriben valores entre sí.

`FOLIO`, `NUMERO_DOCUMENTO` y `QR` son automáticos y la API rechaza mapearlos.
Cada fila válida recibe sus propios valores al preparar su emisión.

Se reutiliza la normalización de generación individual para Texto, Número,
Fecha y Booleano, incluidos obligatoriedad y valores predeterminados. Las fechas
nativas de Excel se convierten a `yyyy-MM-dd`; se recomienda ese formato también
para fechas escritas como texto. Booleanos aceptan true/false, 1/0 y sí/no según
las reglas existentes. Cada error indica fila, columna, variable y motivo.
Una fila totalmente vacía es inválida. Captura dinámica de imágenes/firmas desde
celdas no forma parte de esta etapa; sí se conservan las imágenes del diseño.

El preview no crea documentos, no reserva folios y no genera PDF. Una fila inválida
nunca se emite silenciosamente. Cambiar hoja, mapeo o publicación invalida el preview.

## Modelo y migración

Migración: **`20260918133021_AddLotesExcel`**, aplicada únicamente a MySQL local
después de respaldar SQL y `App_Data`. Su `Up` crea solo dos tablas con sus índices
y relaciones. No altera destructivamente Identity ni las tablas documentales.

- `Lote`: GUID primario/idempotencia, publicación, usuario emisor, fechas UTC,
  estado y huella de la solicitud.
- `LoteDetalle`: lote, fila original, estado, error, documento confirmado opcional,
  instantánea de valores y preparación durable mientras falta confirmar.
- Restricciones únicas en `(LoteId, Fila)` y `DocumentoId`.
- Los conteos total/exitosas/fallidas se calculan de los detalles. Nombres de
  plantilla y emisor se obtienen de relaciones; no se duplican como datos maestros.
- Estados del lote: Preparado, Procesando, Completado, CompletadoConErrores, Fallido.
  Estados de fila: Pendiente, Procesando, Exitoso, Invalido, Fallido.

Se conserva la separación relacional de usuarios, publicaciones, documentos,
emisiones, recursos y variables. `ValoresJson` y `PreparacionJson` son documentos
de instantánea del proceso, no nuevos catálogos: no se debe afirmar que cada
campo interno de esos JSON constituye una columna relacional normalizada. La
preparación contiene datos técnicos sensibles, no sale en el resumen público y
se elimina al confirmar; los valores de entrada permanecen en el detalle para
trazabilidad. Debe definirse una política de retención antes de producción.

## Idempotencia, transacciones y recuperación

- La Web bloquea doble clic y crea una clave GUID estable por confirmación.
- MySQL impide repetir la clave; misma clave/configuración devuelve el mismo
  lote. Cambiar configuración con esa clave devuelve 409.
- Una respuesta de creación perdida se recupera mediante GUID guardado en
  `sessionStorage`. No se guardan datos personales del Excel allí.
- Preparar una fila ya preparada devuelve el mismo folio y preparación, incluso
  después de reiniciar API/Web. No se calculan folios en JavaScript.
- Confirmar una fila ya emitida devuelve el documento existente.
- Bloqueos `SELECT ... FOR UPDATE` en encabezado **y detalles** evitan lecturas
  antiguas de MySQL REPEATABLE READ durante confirmaciones concurrentes.
- El núcleo compartido confirma Documento, DocumentoDato, EmisionDocumento,
  Recurso y enlace al detalle dentro de la misma transacción por documento.
- Un fallo no revierte las demás filas. Reintentar habilita solo filas fallidas
  no confirmadas; no convierte datos inválidos en válidos.
- Reintentar un lote terminado no altera su fecha de finalización.

Esto evita duplicación **técnica**. No decide si un beneficiario puede recibir
otra constancia equivalente: esa regla de negocio no fue inventada.

La transacción de MySQL y el archivo local no constituyen una transacción
distribuida. Se reutiliza la preparación temporal/limpieza de PDF existente;
una terminación abrupta del proceso puede requerir conciliación de archivos
huérfanos. El PDF enviado sigue siendo un artefacto producido por un cliente
autorizado; validación profunda y render confiable en servidor son trabajo futuro.

## API y seguridad

Todas estas rutas tienen prefijo `/api/documentos/lotes` y policy
`CanIssueDocuments` (Administrador o Emisor):

| Método | Sufijo | Función |
|---|---|---|
| POST | `/importaciones` | Cargar `.xlsx` multipart `archivo` |
| DELETE | `/importaciones/{id}` | Descartar importación propia |
| POST | `/preview` | Validar hoja y mapeo |
| POST | ruta base | Crear/recuperar lote idempotente |
| GET | ruta base | Últimos 20 lotes propios |
| GET | `/{id}` | Estado/resultados propios |
| POST | `/{id}/filas/{fila}/preparar` | Preparación durable |
| POST | `/{id}/filas/{fila}/confirmar` | Confirmar PDF |
| POST | `/{id}/filas/{fila}/fallar` | Registrar fallo de render |
| POST | `/{id}/reintentar` | Rehabilitar fallidas |
| GET | `/{id}/pdfs.zip` | ZIP autorizado |

Las escrituras usan la cabecera `X-SistemaDocs-Request` y la protección de origen
existente. Anónimo recibe 401; Diseñador/Consulta, 403. Un lote ajeno devuelve 404,
también para un Administrador distinto de su propietario. No se habilitó gestión
transversal de lotes. Las políticas de consulta documental existentes no cambian.

Los PDF individuales siguen protegidos. El ZIP se arma únicamente con documentos
del lote autorizado, nombres seguros y un máximo agregado de 100 MB; no acepta
rutas suministradas por el usuario. No hay acceso público al Excel ni a rutas
físicas. Los únicos accesos públicos documentales siguen siendo validación por
token/código; las consultas quedan auditadas por el módulo existente.

Credenciales exclusivamente en User Secrets; `App_Data`, SQL, ZIP, Excel, PDF y
capturas de QA fuera de Git. `localhost` funciona solo en la misma computadora:
IP LAN configurable para pruebas móviles y dominio HTTPS para producción siguen
pendientes. No se cambió PublicBaseUrl ni se abrió túnel.

## Pruebas realizadas

| Caso | Resultado | Tiempo observado en la primera ejecución |
|---|---|---|
| 5 filas | 5 éxitos, PDF/folio/token/código distintos | 6.436 s; 1.287 s/documento |
| Excel con errores | 1 éxito, 3 inválidas: nombre vacío, fila vacía, fecha inválida | 1.104 s |
| 25 filas | 25 éxitos; pausa, reinicio y reanudación | 192.051 s incluyendo interrupción y diagnóstico; no es throughput continuo |
| 100 filas | 100 éxitos, 0 fallos | 74.295 s; 0.743 s/documento |

Los tiempos no son un benchmark de producción. Reejecuciones de comprobación
no emitieron más documentos. Se detectó que el reintento de un lote terminado
actualizaba su fecha final y falseaba mediciones posteriores; se corrigió y se
añadió una aserción. Las cifras de la tabla son las observadas antes de esos
reintentos, no las duraciones históricas alteradas por las primeras pruebas.

Comprobaciones adicionales:

- 13 comprobaciones aisladas de lectura y validación Excel, y 8 existentes de
  estados de validación documental, sin modificar MySQL.
- 56 comprobaciones de autorización, login/logout, ZIP, archivos inválidos,
  idempotencia y regresión HTTP de Dashboard, Documentos, Plantillas, Usuarios,
  Configuración y Validación.
- Doble clic, solicitudes concurrentes de creación y confirmación, refresh y
  reintento: sin documentos duplicados.
- Reinicio con fila preparada: conservó GUID y folio; se completaron las 22 filas
  restantes del lote de 25.
- Una generación individual adicional mediante el modal real: PDF autorizado
  y persistencia después de recargar.
- Revisión visual de seis PDF Carta de una página; seis QR distintos decodificados
  y validados anónimamente. No se afirma inspección visual individual de los 100.
- Auditoría SQL: todos los documentos de lote tienen datos, emisión y recurso;
  folios, tokens, códigos y huellas PDF distintos por lote.
- Comprobados existencia, tamaño y SHA256 de **136 PDF locales**, incluidos los
  cuatro previos y la regresión individual.
- Vista móvil a 390 px: sin desbordamiento global; tablas con scroll interno.
- Memoria observada tras el lote de 100: API aproximadamente 233 MB y Web 90 MB.
  Es working set puntual, no pico ni consumo del navegador.

Problemas corregidos durante QA: conflicto de confirmaciones concurrentes por
lectura antigua de detalles; carrera al retirar importación tras crear lote;
fecha final modificada por reintentos; dependencia jQuery ausente del layout de
login; tabla demasiado estrecha en móvil.

### Evidencia y limpieza local

Evidencia privada: `C:\Users\Jorge\Documents\SistemaDocumentos\Verificaciones\2026-09-18-lotes`.
Backups: `C:\Users\Jorge\Documents\SistemaDocumentos\RespaldosBD`.

Se respaldaron SQL y App_Data antes de la migración y nuevamente antes de limpiar
QA (`*_post_lotes_pre_limpieza_20260919-185330.*`). Se retiraron de MySQL los
125 documentos de volumen y el de regresión individual; sus 126 PDF se archivaron
fuera del repo, recuperables junto con el respaldo SQL. No se reiniciaron folios.

Permanecen los cuatro documentos originales y seis muestras: cinco constancias
de participantes QA (folios 000007–000011) y una fila válida del archivo con errores
(000012). La plantilla `Constancia Excel - QA local 2026-09-18` y los dos lotes
de muestra se conservan. Las plantillas originales no fueron reemplazadas.

### Reproducibilidad

`dotnet run --project tests/LotesExcel` ejecuta los 13 controles aislados.
`dotnet run --project tests/ValidacionEstados` ejecuta los 8 controles existentes.
Los scripts `browser-smoke.cjs`, `individual-smoke.cjs`, `security-smoke.cjs` y
`pdf-check.py` son herramientas de integración local, no dependencias del producto.
Requieren API/Web activos, Chrome/Playwright o herramientas PDF según el script,
cuentas de Development en User Secrets y una carpeta de evidencia fuera del repo.
Los scripts de emisión crean datos reales: no ejecutarlos en producción.
Los manifiestos de lotes de volumen archivados se conservan como evidencia, no
deben usarse para reanudar lotes ya limpiados.

## Pendientes y alcance excluido

### Comprobación previa a publicar develop (21 de septiembre de 2026)

El remoto coincidía con `6c4385487b575cffd29717f2b351b32c0d3acf18` antes del
merge; se conservó el historial y no hubo conflictos. Compilación de la solución:
0 errores y 0 advertencias. MySQL activo, tablas Lote/LoteDetalle presentes,
migración aplicada y sin cambios pendientes en EF Core.

Se repitieron los 13 controles Excel, 8 de estados y 56 de seguridad/regresión HTTP.
En navegador se verificaron login, modal individual, publicación/variables,
carga de un Excel de cinco filas, encabezados, mapeo automático/manual, preview y
cancelación. Se comprobaron PDF autorizado, validación pública, logout, permisos
Administrador/Emisor y rechazo de lotes ajenos. Reenvíos concurrentes, confirmación
de fila existente y reintento no emitieron documentos adicionales: permanecieron
10 documentos y dos lotes. La generación individual completa y los lotes de volumen
conservan las pruebas anteriores; en esta revisión no se repitió la emisión.

### Trabajo posterior

Renderizado en servidor/cola durable sin pestaña abierta; volúmenes superiores a
100; Excel `.xls`; vigencia por fila; reglas de duplicación de negocio; retención
y gestión transversal de lotes; conciliación de archivos tras caída abrupta;
endurecimiento del contenido PDF recibido y despliegue HTTPS/almacenamiento común.

No se implementaron correo masivo, firma electrónica avanzada, cancelación
masiva, nube, despliegue ni app móvil. La publicación autorizada se limita al código
de `develop`; datos, secretos y artefactos locales no forman parte del repositorio.
