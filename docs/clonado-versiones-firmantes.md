# Clonado, restauración de versiones y cambio masivo de firmantes

Fecha: 5 de octubre de 2026. Base inicial local/remota verificada:
`ec5880c7e4e4415f9cf96da364257b70b8596093`.

Esta fase se desarrolla **solo localmente sobre develop**. No autoriza push, PR,
ramas nuevas ni cambios a main. La instalación reproducible, backups periódicos,
despliegue y móvil quedan fuera del alcance.

## 1. Auditoría inicial y componentes reutilizados

Se revisaron Plantilla/PlantillaVersion/PublicacionPlantilla, DesignJson visual y
Oficios, Variable/PlantillaVariable, Firmante/Firma/PlantillaFirmante, Documento/
DocumentoDato/DocumentoFirma/EmisionDocumento, preparación, renderer oficial,
worker de lotes, lifecycle y Bitacora. Ya existían guardado por versión, publicación,
resolución server-side de firmas, historial documental, reemisión/sustitución,
autorización por roles y recursos privados. No se crearon motores paralelos.

| Requisito | Estado inicial | Hallazgo |
| --- | --- | --- |
| Clonar plantilla | No cumple | Sin operación canónica de nueva identidad a partir de un snapshot. |
| Clonar versión | Parcial | Crear una versión desde el editor era posible; faltaba copiar una versión histórica completa y seleccionada. |
| Clonar documento | No cumple | Reemisión existente no equivale a captura independiente desde datos históricos. |
| Restaurar versión | No cumple | Sin nueva versión restaurada con procedencia y protección concurrente. |
| Cambio masivo de firmante | No cumple | Reemplazo individual de nombramiento existente; no cambio versionado de múltiples plantillas. |
| Firmante dinámico por cargo | No cumple | Cargo libre y referencias fijas a FirmaId; sin identidad canónica de cargo/titularidad. |

## 2. Inmutabilidad y semántica documental

Ninguna nueva operación modifica PDF, SHA, folio, QR, código de validación,
DocumentoDato, DocumentoFirma ni publicación usada de documentos históricos.

| Acción | Resultado | Relación documental |
| --- | --- | --- |
| Duplicar plantilla | Nueva Plantilla y v1 en borrador, con snapshot seleccionado. | No hereda publicaciones ni historia. |
| Restaurar versión | Nueva versión actual con contenido histórico. | Conserva todas las versiones anteriores y posteriores al origen. |
| Duplicar / Usar como base | Nueva captura editable, seguida del flujo oficial de emisión. | No crea DocumentoRelacion. |
| Reemitir | Sucesor mediante lifecycle existente. | Relación histórica formal. |
| Sustituir | Sucesor confirmado y cancelación controlada del original. | Relación histórica formal y atomicidad existente. |

Una copia documental recibe nuevo DocumentoId, folio, token QR, código, PDF y
EmisionDocumento. No hereda estado cancelado/revocado ni lifecycle. Un documento
revocado/cancelado puede aportar datos si el usuario puede consultarlo y la
publicación/configuración aún puede emitir. Una configuración inactiva no se
reactiva: el servidor devuelve un error y se debe elegir/configurar una vigente.

## 3. Clonar una plantilla y conservar el diseño completo

Desde **Plantillas → Historial → Duplicar** se elige la versión almacenada, no se
asume la última publicada. El nombre sugerido normaliza los prefijos repetidos
"Copia de" y sigue siendo editable, hasta 150 caracteres. La acción copia el
snapshot guardado; cambios sin guardar del editor no son su fuente.

La API copia el JSON entero, sin whitelist que descarte nuevas propiedades: papel,
orientación, tamaño personalizado, cuadrícula, AutoFit, capas, grupos, figuras,
texto, imágenes, QR, firma/sello, tablas, encabezado/pie y propiedades específicas.
Para Oficios se conservan `editorMode: oficio-v1`, Delta, formatos/listas/links,
márgenes, membrete, paginación y configuración institucional. Se copian las
asociaciones de variables, obligatoriedad y valores predeterminados.

Nueva Plantilla/nueva v1, IDs propios, actor actual y fechas UTC. No se copian
publicaciones, IDs de versión ni autor histórico como autor del clon. El origen
queda en notas/Bitacora. No se publica automáticamente.

### Recursos

Cada borrador tiene **su propio Recurso JSON privado**, porque guardar un borrador
sustituye su archivo; compartir el archivo JSON con el original sería inseguro.
Los bytes embebidos del diseño se conservan. Firmas, sellos y logo institucional
mantienen referencias canónicas privadas cuando corresponde, sin duplicar sus
archivos ni exponer rutas físicas.

Antes de copiar se verifica existencia, tamaño, SHA-256 y JSON válido del diseño,
y lectura de los recursos institucionales referenciados. Un recurso ausente impide
crear un clon visible incompleto. Una firma histórica vencida puede conservarse
en un borrador restaurado; publicar/emitir vuelve a exigir disponibilidad vigente.

## 4. Restauración sin reescribir historia

**Historial → Restaurar** exige motivo de 3 a 1,000 caracteres y confirma que se
creará un borrador. Ejemplo probado en visual y Oficios:

`v1 → v2 → v3 → restaurar v1 → v4 = contenido de v1`

v2/v3 no se borran, renumeran ni sobrescriben. El contenido y las variables
proceden del snapshot real. Notas y Bitacora registran versión origen, nueva
versión, usuario, UTC y motivo. La v4 puede revisarse/previsualizarse y publicarse
**solo mediante la acción normal explícita**. Preview no reserva folio ni emite.

El historial muestra número, fecha, autor, estado/publicación y observaciones.
Se preservan las reglas de solo lectura de las versiones publicadas.

## 5. Documento como base

En detalle/historial documental, Administrador/Emisor disponen de una acción
separada **Duplicar / Usar como base**. El servidor aplica la misma frontera de
consulta que el detalle del documento, valida publicación/catalogos/firmantes y
devuelve exclusivamente los datos reutilizables para una nueva captura.

NOMBRE, CURSO, EVENTO y otras variables libres pueden precargarse y editarse.
Se excluyen variables automáticas: folio, número documental, QR y valores
institucionales controlados; también se limpia FECHA para revisión de la nueva
captura. No se copia la vigencia ni la fecha canónica de emisión. Si FECHA está
definida como campo capturable en una plantilla actual, sigue siendo un campo
normal que debe completarse nuevamente: esta fase no redefine su contrato.

El usuario revisa/cambia datos y utiliza preparación/confirmación existentes. El
servidor conserva la autoridad del PDF, folio, QR y firma. No hay copia directa de
una fila Documento ni una preparación creada silenciosamente al abrir el modal.

## 6. Cambio masivo administrativo

Ruta Web: `/Firmantes/CambioMasivo`, accesible desde Firmantes, solo Administrador.

1. Elegir firmante anterior y una versión válida de firma destino.
2. Filtrar institución, tipo documental, nombre de plantilla y publicación activa.
3. Calcular impacto: plantilla/versión, institución, tipo, personas anterior/nueva
   y cantidad de marcadores reemplazados. Ningún diseño cambia en el preview.
4. Seleccionar objetivos, escribir motivo, cantidad exacta y confirmar explícitamente.
5. Aplicar; revisar resultados y los nuevos borradores. Publicación es otra acción.

El impacto examina la **última versión de cada plantilla**, incluida su versión
institucional. El destino debe pertenecer a la misma versión institucional y estar
vigente. No se intenta compatibilizar nombramientos de distintas versiones por
similitud de nombres. La UI conserva el par anterior/destino del impacto revisado
y bloquea controles durante el envío.

Se cambia la referencia fija `firmaId` de los marcadores correspondientes, también
en grupos, y se conserva la configuración exterior/posición/tamaño/rotación. Se
retiran los píxeles/nombre del firmante anterior y se deja un placeholder explícito;
preview institucional/PDF resuelven persona, cargo, firma y sello canónicos nuevos.
Visual y Oficios usan el mismo servicio. Al publicar el borrador se construyen
las asociaciones PlantillaFirmante mediante el flujo existente.

Transacción **por plantilla**, no un bloqueo de todo el conjunto. Resultados:
`Actualizada`, `Existente`, `Omitida`, `Error`, con mensaje y nueva versión cuando
existe. Un error controlado de un objetivo no descarta los demás. Nunca se modifica
una versión publicada ni se sustituye la firma de un documento emitido.

### Concurrencia e idempotencia

Los escritores de plantillas comparten bloqueo MySQL de la fila Plantilla dentro
de transacción. Clonado comprueba el Recurso esperado; restauración y cambio
masivo comprueban versión actual y Recurso esperado. Ante otra edición se devuelve
409, sin last-write-wins silencioso. Destino firmante se bloquea para lectura
compartida durante el cambio, evitando desactivarlo a mitad de la transacción.

Un UUID de operación y la huella del request tipado se registran en Bitacora por
objetivo, junto con el usuario y resultado. Repetir el mismo request/usuario
recupera `Existente`, no añade otra versión. Reutilizar UUID con parámetros/usuario
distintos produce conflicto. No hay una nueva tabla de cola/operaciones.

Fallos inesperados se propagan de forma controlada; objetivos ya confirmados se
recuperan por idempotencia al reintentar. El JSON creado para una transacción que
falla se limpia. Un fallo después de un commit no borra su recurso confirmado.

### Límites

- Hasta **100 objetivos por confirmación**; se probó un conjunto de diez.
- Preview escanea hasta 100 últimas versiones por página y devuelve cursor. Puede
  haber una página sin coincidencias con cursor si las versiones no tienen el
  marcador buscado. No afirma un total global sin escanear todo el conjunto.
- Operación síncrona acotada; no se implementó un segundo worker para miles de cambios.
- Si no hay un destino vigente compatible o faltan recursos, se bloquea el cambio.
- Tras resultado conocido hay que recalcular el impacto para otra operación;
  tras fallo de transporte se conserva UUID para reintentar la misma selección.

## 7. Firmante dinámico por cargo: pendiente explícito

No se implementó resolución dinámica. `Firmante.Cargo` es texto libre y
PlantillaFirmante tiene FirmaId fijo obligatorio. No existe una identidad estable
de cargo institucional con reglas de titularidad única, alcance y vigencia que
permita resolverlo sin ambigüedad. Buscar "el primero activo" por un texto sería
incorrecto y podría firmar con la persona equivocada.

Se conserva **modo fijo** y la resolución canónica existente. Completar modo por
cargo requerirá diseñar la identidad de cargo/nombramiento, migración coherente,
binding explícito fijo/dinámico y errores de titular ausente/ambiguo, con snapshot
del resultado en DocumentoFirma. No se inventaron tablas duplicadas ni se
reclasificaron plantillas históricas automáticamente.

## 8. Contratos, permisos y auditoría

| Endpoint nuevo | Permiso | Resultado |
| --- | --- | --- |
| `POST /api/plantillas/{id}/versiones/{numero}/clonar` | Administrador / Diseñador | 201, Plantilla nueva + v1. |
| `POST /api/plantillas/{id}/versiones/{numero}/restaurar` | Administrador / Diseñador | 201, nueva versión. |
| `POST /api/documentos/{id}/usar-como-base` | Administrador / Emisor y consulta legítima | Datos reutilizables, no emisión automática. |
| `POST /api/firmantes/cambio-masivo/preview` | Administrador | Impacto paginado. |
| `POST /api/firmantes/cambio-masivo` | Administrador | 200 con resultados individuales y `httpEstado`. |

Requests de copia incluyen `disenoRecursoEsperadoId`; restauración también
`ultimaVersionEsperada` y `motivo`. Cambio incluye UUID, anterior/destino, motivo,
confirmación, cantidad exacta y objetivos con versión/Recurso esperados.
400 para entrada/confirmación inválida; 401 sin sesión; 403 sin rol; 404 inexistente;
409 para conflictos/recurso histórico incompatible. En el batch, un conflicto por
objetivo va como `httpEstado: 409` en su resultado, con respuesta global 200.

Bitacora registra clon, documento base, restauración, inicio/cambios/resultados de
cambio masivo y publicación posterior por el servicio existente. Auditoría central
solo devuelve metadatos tipados/sanitizados; no la huella interna de idempotencia,
JSON, firma, token ni bytes. UI usa escape/textContent; consultas parametrizadas.
Consulta/Diseñador no emiten y Emisor/Diseñador/Consulta no hacen cambio masivo.

## 9. QA aislado y preservación histórica

Pruebas mutantes exclusivamente en BD `sistema_documentos_lotes_qa_20260929`,
Storage y keys QA separados de la base principal. Se reutilizaron fixtures seguros
existentes; no se repitió volumen 1,000. Evidencias privadas fuera de Git:
`Documents/SistemaDocumentos/Verificaciones/2026-10-05-clonado-versiones-firmantes`.
Credenciales y browser local permanecen en User Secrets, nunca en tests/documentación.

Baseline principal real: **65 documentos / 99 recursos**. Se compararon antes/
después todos los registros ordenados de 16 tablas: Documento, DocumentoDato,
EmisionDocumento, DocumentoFirma, DocumentoRelacion, DocumentoEstadoHistorial,
Recurso, Plantilla, PlantillaVersion, PlantillaVariable, PlantillaFirmante,
PublicacionPlantilla, Persona, PersonaVersion, Firmante y Firma. También se
verificaron los bytes/SHA de los 99 recursos: idénticos. Login/auditoría operativa
pueden registrar consultas normales; no se consideran alteración del PDF histórico.

### Matriz final con evidencia

| Requisito | Resultado observado |
| --- | --- |
| Duplicar plantilla/versiones específicas | Probado: diez clones visuales/Oficio, IDs nuevos, v1 no publicada y JSON/variables completos. |
| Plantilla avanzada histórica | Probado: lectura principal sin escritura; snapshot de nueve elementos copiado en QA, comparación completa y preview. Solo IDs institucionales/firmantes adaptados al cruzar bases. |
| Modificar clon y guardar como nuevo | Probado: edición independiente, original intacto; generación nueva desde datos cambiados. |
| Oficio clonado | Probado: snapshot Delta/configuración, historial/preview, PDF oficial y lote. |
| Historial v1/v2/v3 y restauración v1→v4 | Probado en visual y Oficio, JSON/variables recuperados, v2/v3 intactas. |
| Publicación después de restaurar | Probado: borrador inicial, publicación explícita QA y nueva emisión. |
| Duplicar documento | Probado: datos editables, nombre/curso diferentes, identidad/folio/código/QR nuevos, sin relación lifecycle. |
| Documento revocado como base | Probado en QA; la nueva emisión no hereda revocación. |
| Impacto, motivo y confirmación de cantidad | Probado vía API y UI administrativa, confirmaciones inválidas rechazadas. |
| Cambio masivo | Probado diez objetivos visuales/Oficio; nuevos borradores y versiones originales intactas. |
| Firmante histórico A / nuevas emisiones B | Probado: DocumentoFirma histórico y SHA intactos; nuevas firmas canónicas B. |
| Individual y masiva | Probado nueve emisiones del conjunto principal, incluidas cinco filas de lote con B. |
| QR/manual y persistencia | Probado consultas públicas/manuales y recarga tras reiniciar API/Web; nueve QR decodificados físicamente. |
| Exportaciones | Probado PDF, PNG, JPG, ZIP, combinado, reporte XLSX y folios CSV. ZIP cinco PDF y combinado cinco páginas verificados. |
| Permisos | Probado anónimo/Consulta/Emisor/Diseñador/Administrador conforme a la matriz. |
| Auditoría/XSS | Probado motivo accesible sin huella privada, nombre con sintaxis HTML mostrado literalmente. |
| Concurrencia | Probado restauración simultánea Administrador/Diseñador: 201/409; dos solicitudes administrativas de cambio: diez ganadoras y diez conflictos. No se creó un segundo administrador QA. |
| Idempotencia | Probado reintento de cambio sin nuevas versiones; UUID con otro contenido rechazado; lifecycle conserva idempotencia. |
| Recurso ausente / firma vencida | Probado ausencia física de JSON y referencia de firma inexistente: no clon parcial; destino vencido rechazado; restauración histórica borrador permite conservarlo, publicar lo rechaza. |
| Reemisión y sustitución | Probado dos sucesores QA; original íntegro, sustitución cancela solo tras confirmación del nuevo. |
| Firmante por cargo | **Pendiente**, no implementado ni probado; razón en sección 7. |

En total se crearon **once emisiones QA** en esta fase: nueve del escenario
principal (dos A/B, dos desde documento base y cinco de lote) y dos de lifecycle.
Los reintentos de pruebas reutilizan el manifiesto privado y no vuelven a emitir.
La inspección QR física registrada corresponde a nueve del conjunto principal,
no se declara decodificación física de los dos sucesores adicionales.

### Regresión y validación técnica

- Integración repetida final: 126 comprobaciones, diez plantillas/nueve documentos,
  cambio concurrente/idempotente y persistencia. Primera ejecución completa: 176.
- Casos límite/UI/lifecycle: ejecución final 26; primeras ejecuciones incluyeron
  creación real mediante modal y alcanzaron 44 y 33 respectivamente.
- Snapshot avanzado: siete comprobaciones y preview sin errores JS.
- Confirmación Web final: 18 comprobaciones; controles bloqueados durante preview
  y envío, destino idéntico al revisado, un nuevo borrador y ninguna emisión.
- Regresión existente: 65 comprobaciones / 14 pantallas y editor.
- Oficios: 41 comprobaciones / once casos nativos de PDF.
- Renderer compartido: 26 comprobaciones de lifecycle/concurrencia/recuperación,
  pico dos; 29 de fallos con 503/504/409 controlados.
- PDF/QR físico, raster y muestras visuales, exports y UI escritorio/390 px.
- Build completo: **0 errores / 0 advertencias**. Sintaxis JS comprobada.
- EF: sin diferencias de modelo y sin migraciones pendientes en diagnóstico QA.
- Auditoría NuGet/transitivas: ninguna vulnerabilidad reportada por sus fuentes.

Fallos iniciales del harness (campos obligatorios adicionales y assertions de
borrador/estado después de publicar/cancelar explícitamente) se corrigieron y se
repitieron; no se contaron como pruebas aprobadas hasta tener salida satisfactoria.
No se ocultan detrás de un build correcto.

### Mediciones locales

Una muestra de clon: **59 ms**; restauración: **55 ms**. Dos solicitudes
administrativas concurrentes sobre diez objetivos: **601 ms** combinados, diez
nuevas versiones y diez conflictos. Incluyen API/MySQL/archivo en esta laptop;
no son SLA ni benchmark de producción. No se ejecutó el ensayo opcional de cien
configuraciones ni miles de cambios.

## 10. Modelo, dependencias y pendientes

Sin entidades/campos nuevos ni migración: se reutilizan PlantillaVersion, variables,
referencias de firma, notas y Bitacora. Sin transformación de datos principales,
por tanto no se creó un backup pesado nuevo; backups existentes permanecen intactos.
Ninguna dependencia o asset nuevo, sin cambios a Quill/Fabric/PDFsharp/Playwright.

El advisory Quill 2.0.3 y la incertidumbre de su bundle transitivo documentados en
`editor-oficios.md` permanecen **riesgo pendiente de producción**. Se conservan
Delta, validación server-side, restricciones de embeds/links, seguridad red/file,
sandbox y CSP sin `unsafe-eval`. No se sustituyó la librería en este alcance.

Pendientes honestos: firmante dinámico por cargo; browser reproducible/Linux;
compatibilidad manual si la publicación origen ya no puede emitir; prueba de cien
configuraciones y scheduler para miles si se requiere posteriormente. No se
reactiva una publicación incompatible ni se actualizan automáticamente documentos
emitidos o preparaciones ya congeladas. Los nuevos borradores requieren revisión
y publicación consciente. La fase queda local para revisión, **sin push**.
