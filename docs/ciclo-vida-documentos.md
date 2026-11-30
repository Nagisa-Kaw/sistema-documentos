# Ciclo de vida documental

## Estado de la fase

Implementado localmente el 22 de septiembre de 2026, con cierre de verificación el 28 de septiembre, directamente sobre `develop`, partiendo de `04c3e65342db6df901f1e19d24871230953389a3`. Sin push, PR, nuevas ramas ni cambios en `main`. API, MySQL y archivos siguen en la laptop; no es un despliegue.

## Reglas funcionales

La **cancelación** invalida una emisión por error de datos, duplicación, emisión equivocada, decisión administrativa o sustitución. La **revocación** retira posteriormente la autorización de un documento que fue válido. Son reglas internas del sistema, no definiciones jurídicas universales.

Se reutiliza `EstadoDocumento` y se centraliza su interpretación en `DocumentoEstados`. Cancelado y Revocado tienen prioridad sobre la fecha de vencimiento. Vencido se reconoce tanto por estado persistido como por `VenceEl <= UTC actual`; la Web administrativa y la consulta pública usan el mismo criterio.

| Origen efectivo | Operación | Resultado |
|---|---|---|
| Vigente | Cancelar | Cancelado |
| Vigente | Revocar | Revocado |
| Cancelado / Revocado / Vencido | Cancelar o revocar | 409, sin cambio |
| Cualquier estado | Reactivar | No existe esta operación |
| Cualquier estado sin sucesor | Reemitir | Documento independiente nuevo; original intacto |
| Vigente sin sucesor | Cancelar y reemitir | Original Cancelado + nuevo Vigente, en una transacción |

Decisión conservadora explícita: no se cancela ni revoca un vencido hasta que exista una regla aprobada. Sí puede originar una nueva emisión, corrigiendo su vigencia. Cada documento tiene como máximo un sucesor directo; una corrección posterior continúa desde ese sucesor. No se permiten ramificaciones ni reactivaciones silenciosas.

Motivos obligatorios centralizados: `ErrorDatos`, `Duplicado`, `EmisionIncorrecta`, `SolicitudAdministrativa`, `Sustitucion`, `Otro`. La observación admite hasta 2000 caracteres y es obligatoria cuando se elige Otro. No había catálogo implementado reutilizable: las etiquetas se resuelven desde el código, sin duplicarlas en las filas ni crear administración de catálogos innecesaria.

## Modelo revisado y migración

Se revisaron las entidades, migraciones y tablas reales, además de `SistemaDocumentos_3FN_Mejorada.mwb` y `01_crear_bd.sql` de la carpeta local `Downloads/SistemaDocumentos_BD_3FN_Mejorada`.

El modelo conceptual contempla `CancelacionDocumento`, pero ese concepto no estaba implementado en EF/MySQL. Se generaliza en **DocumentoEstadoHistorial**, sin añadir además otra tabla de cancelaciones. `RevocacionFirma` es otro concepto: revocar una firma no equivale a revocar un documento y no se modifica en esta fase. No existía una relación documental implementada.

Migración local: **`20260923031910_AddCicloVidaDocumentos`**. La fecha del nombre corresponde a UTC. `Up` solo crea tres tablas, índices, checks y claves foráneas restrictivas:

- **DocumentoEstadoHistorial**: documento, estado anterior/nuevo, código de motivo, observación, usuario y fecha UTC. Una invalidación terminal por documento mientras no exista restauración aprobada.
- **DocumentoRelacion**: origen, destino, tipo Reemite/Sustituye, usuario y fecha UTC. Origen como clave y destino único; no permite autorrelación. Se recorre origen → documento nuevo; para `Sustituye`, el destino sustituye al origen.
- **ReemisionSolicitud**: operación durable con GUID de idempotencia, actor, origen, hash de solicitud, preparación, expiración, motivo y resultado. El JSON es una instantánea operativa temporal del protocolo de generación, no una entidad documental alternativa; se elimina del registro al confirmar. Los pendientes expirados dejan de ser utilizables, pero aún no existe purga automática.

No se copian nombres de usuarios, folios o etiquetas de motivos en las relaciones. Los hechos del historial y las relaciones se separan y referencian por FK, manteniendo normalizados los datos de dominio. La instantánea JSON sigue el patrón operativo existente de los lotes; no se presenta como una normalización de todo el modelo conceptual antiguo. El `.mwb` de referencia no se reescribió: la migración y el snapshot EF describen el esquema ejecutable actual.

`Bitacora` se reutiliza para auditoría, pero no sustituye el historial relacional. No se borraron ni alteraron destructivamente Identity, documentos, emisiones, firmas, lotes ni recursos.

Antes de aplicar la migración se crearon, fuera del repo:

- `C:\Users\Jorge\Documents\SistemaDocumentos\RespaldosBD\sistema_documentos_pre_ciclo_vida_20260922-211226.sql`
- `C:\Users\Jorge\Documents\SistemaDocumentos\RespaldosBD\App_Data_pre_ciclo_vida_20260922-211226.zip`

Los respaldos anteriores permanecen conservados.

## Permisos y endpoints

Policy nueva **CanManageDocumentStatus**, exclusivamente Administrador. No se concedió a Emisor autorización para invalidar documentos propios ni de terceros. La generación individual/Excel normal conserva sus permisos anteriores. Historial requiere CanViewDocuments: Administrador, Emisor o Consulta; solo Administrador recibe observaciones privadas y el usuario del evento. Diseñador no tiene lectura documental administrativa.

| Método y ruta | Acceso / resultado |
|---|---|
| POST `/api/documentos/{id}/cancelar` | Admin, 200; motivo y confirmación obligatorios |
| POST `/api/documentos/{id}/revocar` | Admin, 200; motivo y confirmación obligatorios |
| GET `/api/documentos/{id}/historial` | Lectura documental autorizada, DTO específico |
| GET `/api/documentos/motivos` | Admin, códigos y etiquetas |
| GET `/api/documentos/{id}/reemision/datos` | Admin, datos originales, publicación y sucesor si existe |
| POST `/api/documentos/{id}/reemision/preparar` | Admin, 200; GUID de idempotencia y preparación |
| GET `/api/documentos/{id}/reemision/{operationId}` | Admin y propietario de la operación, recuperación |
| POST `/api/documentos/{id}/reemision/confirmar` | Admin y propietario de la operación, 201 con el nuevo documento o el resultado ya confirmado |

400 para datos/confirmación inválidos; 401 sin sesión; 403 por rol; 404 si no existe o no pertenece la operación; 409 ante transición inválida, preparación expirada o conflicto de idempotencia/sucesor. No se exponen entidades EF ni rutas físicas.

Los endpoints públicos por token QR y código siguen siendo de solo consulta documental, con auditoría y límites existentes. Devuelven el estado efectivo y, para cancelado/revocado, la fecha UTC del cambio. **No** exponen motivo administrativo, observación, actor, hashes ni relación interna. La API pública responde sin caché para no conservar un resultado vigente anterior a la invalidación. Una página ya abierta se actualiza al consultar/recargar; no se implementó transmisión en tiempo real.

## Transacciones, idempotencia y evidencia histórica

Cancelación/revocación bloquean la fila Documento (`FOR UPDATE`), validan la transición y guardan estado + historial + Bitacora en una transacción. Dos invalidaciones concurrentes producen una aceptación y un 409, nunca dos eventos.

La reemisión reutiliza `DocumentosService.PrepareCoreAsync`, el renderizador actual y `GeneratePreparedAsync`; no duplica el motor de folios, PDF ni firmas. Se puede elegir la publicación original o una nueva, pero deben corresponder al mismo tipo e institución lógica. No se cambia de publicación automáticamente. La publicación debe seguir activa y sus firmantes disponibles al confirmar. Las firmas se resuelven de nuevo y se registra un nuevo DocumentoFirma; la firma histórica permanece igual.

La preparación queda ligada a usuario, origen y hash de petición. Misma clave y mismos datos recuperan la preparación; cambiar datos con la misma clave devuelve 409. La confirmación vuelve a bloquear el original y la operación, comprueba vigencia/publicación/firma y enlaza el resultado dentro de la transacción existente de emisión. El registro de éxito conserva el ID nuevo y borra la preparación JSON. Repetir la confirmación devuelve el documento existente, incluso después de reiniciar; nunca genera otro PDF/folio. Una restricción de sucesor único protege también frente a claves de idempotencia distintas.

En sustitución, el original se cancela **solo dentro de la confirmación exitosa** del nuevo Documento, DocumentoDato, EmisionDocumento, Recurso y DocumentoFirma. Si falla el PDF o la validación, se revierte el conjunto y se limpia el archivo pendiente. Nunca se cancela al preparar.

No se reescribe, marca con agua ni regenera ningún PDF original; no cambian su QR, código, hash ni firma. `/pdfs.zip` genera el ZIP bajo demanda con los PDF históricos autorizados, sin renderizarlos de nuevo ni excluir silenciosamente los cancelados. Sus bytes internos se conservaron; no se exige un SHA fijo del contenedor ZIP, que se construye en cada petición. Las estadísticas históricas del lote no cambian por invalidar un documento individual.

Auditoría: eventos correctos de cancelación, revocación, preparación y reemisión mediante Bitacora en su transacción; intentos fallidos mediante un middleware de alcance estricto, incluido rechazo de autorización/modelo. Registra acción, ID, actor disponible, UTC, IP y resultado HTTP, sin cuerpo completo ni tokens. Si MySQL no está disponible tampoco puede garantizarse escribir auditoría en esa misma base: queda el error de infraestructura en el log.

## Interfaz

`/Documentos` mantiene el diseño existente y añade filtro Revocado; Ver/Historial; Cancelar y Revocar solo para Admin y estado Vigente; y Reemitir para Admin. Si ya existe sucesor se informa y se dirige a consultar el historial, en vez de iniciar otro sustituto.

Los modales muestran folio, beneficiario, tipo, estado, advertencia irreversible, motivo, observación y confirmación explícita. Historial ordena emisión, firma visual, cambio y relación; resume las consultas públicas y enlaza ambos folios. La reemisión reutiliza el formulario de variables con datos anteriores, permite elegir publicación y ofrece cancelar el original al confirmar. El historial de reemisión también conserva motivo, actor y observación con su filtro de privacidad.

La pestaña guarda únicamente el GUID pendiente en sessionStorage. Tras recargar, Reanudar recupera la misma operación; no guarda credenciales, códigos ni diseño allí. Puede descartarse una preparación vencida para corregir datos, sin eliminar un resultado confirmado. No se puede cerrar/cambiar la operación del modal mientras está renderizando o confirmando. Se revisaron modales en escritorio y a 390 px de ancho, sin desbordamiento.

## Pruebas realizadas

Se reutilizaron muestras QA y se emitieron **solo tres documentos nuevos**: reemisión, sustituto y una muestra vencida. No se repitió ningún lote de 100.

| Prueba | Original | Resultado |
|---|---|---|
| Cancelación | CONSTANCIA-2026-000145 | Cancelado; historial/auditoría, QR/código coinciden, PDF igual |
| Revocación | CONSTANCIA-2026-000148 | Revocado; dos peticiones concurrentes: 200/409, PDF igual |
| Reemisión simple | CONSTANCIA-2026-000139 | Nuevo **CONSTANCIA-2026-000150**, original Vigente, relación Reemite |
| Cancelar y sustituir | CONSTANCIA-2026-000141 | Nuevo **CONSTANCIA-2026-000151**, original Cancelado, relación Sustituye |
| Vencimiento | CONSTANCIA-2026-000152 (QA nuevo) | Vencido; cancelar/revocar da 409 |

La reemisión simple pasó de la versión personal histórica 1 a la actual 2 del firmante, sin alterar DocumentoFirma original. Folio, token QR y código nuevos son distintos de los originales. Los PDF nuevos y el antiguo cancelado se renderizaron y revisaron visualmente: hoja Carta, firma/QR legibles y sin recortes; se decodificaron cuatro QR físicos y se consultaron anónimamente.

SHA-256 antes = después:

| Documento original | SHA-256 invariable |
|---|---|
| 000145 cancelado | `1be0ff135e0d5c5a40cbc3155893a25ed609d1bab035aba922952111cf83a38a` |
| 000148 revocado | `aca536908397cc2db054d8a3c5012e2cff1b59e4168e6ca63dc046159b8e5a33` |
| 000139 reemitido | `abc483dafc5858f9caa836136e831f3ce5cdbc63c3fe014cd54e51180873511f` |
| 000141 sustituido | `24964f7e2d969e745875d1de3b342f45b104f017d1251a33de550c7d89858fb3` |

Además, **los 18 PDF preexistentes coinciden byte por byte con el respaldo pre-migración**. Los cinco archivos del ZIP del lote también coinciden; dos de esos documentos fueron cancelados individualmente y el lote conserva su resultado histórico.

Comprobaciones adicionales:

- PDF inválido en sustitución: 400, original aún Vigente, sin documento nuevo.
- Dos preparaciones iguales: misma preparación. Datos distintos con esa clave: 409.
- Dos confirmaciones simultáneas: mismo ID de sustituto; exactamente un documento adicional.
- Reenvío HTTP, recarga y recuperación de operación confirmada: mismo resultado, sin duplicados.
- Reinicio real de API y Web: preparación pendiente recuperada, estados/PDF/QR/código/historial persistidos. La preparación QA de recuperación se deja expirar, sin emitir.
- Anónimo 401 y Diseñador/Consulta/Emisor 403 en las cuatro operaciones de escritura. Consulta/Emisor sin observaciones ni actor en historial.
- 8 casos de validación pública y 16 transiciones aisladas; 13 comprobaciones aisladas Excel/validación.
- Editor: escala, rotación, bloqueo, visibilidad, alineación, zoom, multiselección, grupo/desgrupo, duplicado, borrado, undo/redo, JSON y vista previa. Otras pantallas respondieron 200 sin errores JavaScript.
- Excel: carga/mapeo/preview de cinco filas sin emitir; lote existente de cinco, reintentos sin duplicados y ZIP; 56 comprobaciones de permisos/regresión.
- Firmantes y publicación: 83 comprobaciones de permisos, archivos inválidos, inactivo/vencido, recurso ausente, marcadores inválidos e inmutabilidad de versión publicada; 21 documentos antes y después, sin emisiones parciales.
- Compilación completa: 0 errores y 0 advertencias; siete migraciones aplicadas, incluido ciclo de vida, sin diferencias de modelo pendientes.

El pase final repetible de ciclo de vida realizó 64 comprobaciones HTTP sobre las mismas muestras, además de las aserciones de datos/hashes. En la ejecución HTTP local aparece el aviso preexistente de puerto de redirección HTTPS no determinado; no es una advertencia de compilación ni se cambió a despliegue HTTPS en esta fase.

**Cierre del 28 de septiembre:** se repitieron compilación (0/0), pruebas aisladas (8 + 16 + 13), migraciones, ciclo de vida (64), PDF/QR/ZIP y revisión de secretos. Se preparó una operación nueva sin emitir, se reiniciaron API y Web y `persistence-ui.cjs verify` completó recuperación, mismo sustituto, modales móviles y carga/mapeo/preview de cinco filas sin nuevos documentos. El 409 pendiente correspondía a una preparación expirada, confirmado por su respuesta; el plazo local es de 10 minutos. También se corrigió el script de Excel para leer el ID desde `publication.json`, no desde un campo inexistente del manifiesto del lote. No fue necesario cambiar de nuevo el código de la aplicación. Las pruebas de editor y 56/83 verificaciones de Excel/firmantes descritas arriba corresponden al pase inicial de esta misma implementación.

Scripts: `tests/CicloVida/lifecycle-smoke.cjs`, `persistence-ui.cjs` (prepare / reinicio / verify), `pdf-check.py`, más las regresiones existentes. Los smoke dependen de los manifiestos QA locales y no deben ejecutarse sobre una base productiva. Evidencias fuera de Git: `C:\Users\Jorge\Documents\SistemaDocumentos\Verificaciones\2026-09-22-ciclo-vida`. Credenciales solo desde User Secrets, sin imprimirlas.

## Límites y pendientes deliberados

- No se implementan cancelación masiva, restauración, firma criptográfica/e.firma, correo, nube, móvil ni despliegue.
- Admin es el único operador de ciclo de vida; permitir Emisor o invalidar vencidos necesita aprobación funcional futura.
- Un sucesor directo por documento. No hay política de ramificaciones ni deshacer invalidaciones.
- Los PDF históricos no indican visualmente el nuevo estado: se consulta por QR/código. Un ZIP descargado conserva la evidencia histórica, no certifica vigencia actual.
- El renderizado sigue en el navegador, con las limitaciones de confianza/contenido del PDF ya documentadas en generación/firmantes. No se añade firma criptográfica ni renderizado confiable en servidor.
- BD y sistema de archivos no tienen una transacción distribuida. Se conserva la promoción/limpieza existente ante errores controlados; un apagado abrupto requiere revisión/reconciliación de archivos y respaldo. La atomicidad de original/nuevo/historial/relación sí está dentro de MySQL.
- Pendientes expirados conservan su instantánea hasta una futura política de limpieza; no exponer la tabla ni sus JSON. La auditoría no tiene todavía retención/alertas operativas.
- `localhost` solo funciona desde la misma computadora; HTTPS, dominio/IP LAN, almacenamiento compartido e institución definitiva siguen pendientes. No se cambiaron credenciales ni configuración de red.

La fase queda lista para revisión del usuario, **no publicada**. El push de develop requiere autorización explícita posterior.
