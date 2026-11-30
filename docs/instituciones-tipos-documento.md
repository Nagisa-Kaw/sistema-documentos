# Instituciones, tipos documentales y folios

## Auditoría previa - 28 de septiembre de 2026

Inicio local en develop sincronizado: `f9eec848152fd2f0c5b667288bfee640d5fc4d94`. Esta fase no autoriza push, nuevas ramas ni cambios en main.

Se revisaron EF, migraciones, servicios/DTO/controladores, editor, emisión, Excel, reemisión, firmantes, validación y el SQL/XML del modelo `SistemaDocumentos_3FN_Mejorada.mwb`. Existen Institucion (identidad), InstitucionVersion (nombre/contacto/logo), TipoDocumento (código/nombre sin versión), PlantillaVersion (tipo e institución exacta), PublicacionPlantilla, Documento, EmisionDocumento, FolioSecuencia y Firmante asociado a InstitucionVersion. El conceptual tiene ConfiguracionInstitucion genérica, pero no resuelve el historial tipado de nombres/reglas de folio y no está implementada. No existe TipoDocumentoVersion ni administración Web de catálogos.

MySQL inicial: institución 1, versión 1 «Institución por configurar»; tipo 1 CONSTANCIA; 21 documentos; 2 firmantes; 5 publicaciones. Todas las versiones de plantilla del tipo 1 refieren institución 1. La secuencia (tipo 1, año 2026) valía 156. No se reinició ni se reescribieron folios. Los 21 PDF se compararon con el respaldo y son idénticos.

Respaldo previo fuera de Git, carpeta `C:\Users\Jorge\Documents\SistemaDocumentos\RespaldosBD`: SQL y ZIP App_Data con sufijo `pre-instituciones-tipos-folios_20260928-131834`.

## Decisiones de diseño

- Institucion conserva identidad/fecha y gana estado activo. Nombre, siglas, dirección, correo, teléfono y logo permanecen exclusivamente en InstitucionVersion. Crear/editar/cambiar logo produce una versión nueva; no hay UPDATE/DELETE de versiones en la API. La fecha de creación indica desde cuándo existe la versión, y la publicación determina la versión documental exacta. No se añaden intervalos de vigencia redundantes ni campos especulativos.
- TipoDocumento conserva clave estable global y gana institución/estado. Nombre/descripción y formato de folio pasan a TipoDocumentoVersion; no se dejan dos fuentes editables del mismo dato. La migración copia los valores existentes antes de retirar sus antiguas columnas. La relación institucional solo se completa si las referencias existentes demuestran una única institución; una relación ambigua queda nula y no sirve para configuraciones nuevas.
- PublicacionPlantilla fija TipoDocumentoVersion, además de la InstitucionVersion ya fijada por PlantillaVersion. Un cambio administrativo posterior requiere otra publicación para aplicar la nueva configuración. Las publicaciones viejas siguen usando sus nombres/prefijos originales mientras institución/tipo permanezcan activos.
- Se conserva la llave FolioSecuencia (TipoDocumentoId, Anio): cada tipo pertenece a una sola institución, por lo que agregar InstitucionId a la llave sería redundante. No se usa MAX(folio)+1; se mantiene la reserva atómica MySQL y la unicidad de EmisionDocumento.Folio. Las reservas descartadas pueden dejar huecos.
- Formato controlado `{PREFIJO}-{AAAA}-{CONSECUTIVO:N}`, con longitud N entre 1 y 12, sin código/expresiones arbitrarias. El prefijo usa letras ASCII mayúsculas/números. Para evitar colisiones entre contadores, un prefijo ya utilizado por otro tipo no se reutiliza, incluso si es histórico; las escrituras administrativas se serializan para validar esta regla.
- Administrador administra; Diseñador/Emisor consultan opciones activas necesarias; Consulta conserva los selects limitados usados por el visor de plantillas (ID, nombre, código/siglas e institución), no el catálogo administrativo ni sus contactos/logos. Anónimo no accede a catálogos. Desactivar no invalida documentos emitidos, pero bloquea nuevas publicaciones/emisiones, incluyendo confirmaciones pendientes.
- Se reutilizan el núcleo de emisión, la resolución de firmas, Bitacora y Recurso. Los logos se guardan bajo App_Data/recursos/instituciones; los bytes no entran a MySQL. El editor conservará sus imágenes decorativas sin convertirlas silenciosamente en logos institucionales.

## Estado de implementación

Implementado y validado localmente el 28 de septiembre de 2026. MySQL local actualizado. Sin push, sin ramas nuevas y sin cambios en main. No representa un despliegue público.

## Modelo y migración

Migración: `20260928192613_AddInstitucionesTiposDocumentoConfig`.

| Entidad/tabla | Cambio |
| --- | --- |
| Institucion | `Activa`; identidad estable, sin nombres duplicados |
| InstitucionVersion | Reutilizada sin nuevas columnas: nombre, siglas, dirección, correo, teléfono, logo y fecha |
| TipoDocumento | `InstitucionId` y `Activo`; `Codigo` estable y único |
| TipoDocumentoVersion | Nueva: número, nombre, descripción, prefijo, formato y fecha |
| PublicacionPlantilla | FK `TipoDocumentoVersionId`, configuración inmutable seleccionada al publicar |
| Variable | Tres variables automáticas adicionales |
| Recurso / Bitacora | Reutilizadas sin cambios de esquema para logos/auditoría |
| FolioSecuencia / Documento / EmisionDocumento / Identity | Sin cambios de esquema ni renumeración |

Relaciones: Institucion 1:N InstitucionVersion; Institucion 1:N TipoDocumento; TipoDocumento 1:N TipoDocumentoVersion y 1:N PlantillaVersion; PlantillaVersion N:1 InstitucionVersion; PublicacionPlantilla N:1 TipoDocumentoVersion y 1:1 PlantillaVersion. La publicación valida que su configuración pertenezca al mismo tipo de la versión de plantilla. Documento conserva PublicacionPlantilla; Firmante conserva InstitucionVersion, sin reasignaciones automáticas.

No se añaden nombre institucional o prefijo a la identidad estable ni una segunda copia editable del nombre del tipo. Los datos variables dependen de su versión; la publicación y los documentos apuntan a ella. Se reutiliza el diseño normalizado existente, sin afirmar que esta fase sea una certificación formal de 3FN de toda la BD heredada.

`Up()` copia nombres/descripciones/códigos a versiones iniciales **antes** de retirar las columnas originales; enlaza publicaciones y deduce institución solo cuando todas las referencias coinciden. Se revisó antes de aplicar. No toca Identity, PDFs, firmas ni documentos antiguos. Actualmente no hay tipos con asociación ambigua.

`Down()` rechaza explícitamente la eliminación del historial: volver al modelo anterior exige restauración conjunta autorizada de SQL + App_Data, no un downgrade destructivo. MySQL puede confirmar DDL individualmente; nunca ejecutar la migración sin respaldo. El archivo conceptual `.mwb` se inspeccionó como referencia y no se sobrescribió: el esquema efectivo de esta fase está en las migraciones EF.

## Versionado y folios

- Toda edición de institución/tipo, incluso sin uso previo, agrega una versión. `VersionEsperada` evita que una pantalla desactualizada sobreescriba decisiones recientes (409). Índices únicos `(InstitucionId, Numero)` y `(TipoDocumentoId, Numero)` protegen numeración.
- No existen endpoints para borrar ni actualizar versiones históricas. Activación/desactivación corresponde a la identidad estable; no cambia el resultado histórico de QR ni reactiva/cancela documentos.
- El catálogo usa `GET_LOCK` de MySQL y transacción para serializar versiones y verificar reserva histórica de prefijos entre instancias. La bitácora guarda usuario, UTC, acción, entidad, resultado y metadatos mínimos, no imágenes ni contraseñas.
- Publicación y confirmación toman lecturas bloqueantes compartidas de institución y tipo. Una desactivación confirmada antes de emitir causa 409; una emisión que obtiene primero los bloqueos termina antes de la desactivación. No quedan documentos parciales.
- La secuencia sigue siendo `(TipoDocumentoId, Anio)`, año UTC; reserva atómica `INSERT ... ON DUPLICATE KEY UPDATE ... LAST_INSERT_ID`. El índice único de `EmisionDocumento.Folio` permanece. Las reservas se consumen aun si se descarta/expira una preparación: **se permiten huecos**, no duplicados.
- Formato único controlado: `{PREFIJO}-{AAAA}-{CONSECUTIVO:N}`, N=1..12. El prefijo inicia A-Z, seguido de A-Z/0-9, máximo 40. Se rechazan saltos de línea, expresiones, símbolos y formatos no reconocidos. La longitud es mínima: el contador no se trunca al superar N dígitos.
- El prefijo queda reservado al tipo que lo usó; otro tipo no puede reutilizarlo, ni al desactivar el primero. Cada tipo pertenece a una institución; para otra institución se crea otro tipo y clave/prefijo únicos.
- Cambiar prefijo no reinicia el contador. **Publica una nueva versión de plantilla para aplicar la nueva configuración**. Las publicaciones existentes continúan con la configuración que congelaron, incluso si se siguen usando para nuevas emisiones. Así no se altera una preparación ni una publicación histórica silenciosamente.

## Pantallas y uso

1. Administrador abre `/Instituciones`, crea la identidad y su versión 1 con datos reales autorizados.
2. En Detalle/Historial consulta todas las versiones y tipos asociados; cambiar datos o logo crea la siguiente versión. La institución histórica «Institución por configurar» no se renombró.
3. En `/TiposDocumento` crea un tipo dentro de la institución, con clave estable, nombre y prefijo/formato. Las ediciones crean versiones; no permiten cambiar su institución ni clave estable.
4. En `/Plantillas`, Nueva versión recarga catálogos, conserva la institución de origen si está disponible y filtra tipos por institución. Selecciona explícitamente la versión institucional deseada. No se cambia automáticamente a la institución nueva.
5. Agrega si corresponde `{{INSTITUCION}}`, `{{SIGLAS_INSTITUCION}}`, `{{TIPO_DOCUMENTO}}`; se resuelven desde la publicación y no se solicitan al emisor ni al mapear Excel.
6. Para firmas de una nueva versión institucional, configura un nombramiento nuevo y selecciónalo en la nueva plantilla. No se trasladan los firmantes antiguos.
7. Publica: valida tipo/institución activos, pertenencia, configuración, diseño, recursos institucionales y firmantes. Individual, Excel y reemisión usan el mismo núcleo de dominio.

Ambas pantallas reutilizan layout/tabla/modales existentes, búsqueda y filtro de estado. Sidebar/pantallas administrativos solo para Administrador. Se verificaron escritorio y móvil de 390 px, sin desbordamiento horizontal de página; la tabla tiene desplazamiento propio.

### Logo

PNG exclusivamente, máximo 2 MB, validación extensión/MIME/firma y estructura PNG/CRC, límites de dimensiones del almacenamiento de firmas (4096 por lado y 8 millones de píxeles), nombre GUID, SHA-256 verificado al leer. Recurso almacena metadatos y URI relativa; bytes bajo `App_Data/recursos/instituciones`. La lectura administrativa sirve bytes, no la ruta física. La carga agrega versión y conserva todos los logos anteriores. Un rechazo posterior elimina únicamente el nuevo archivo sin referencias.

El logo administrado **no se convierte en una imagen decorativa ni se inserta automáticamente en el editor/PDF**. El marcador semántico `institucion-logo` se difiere expresamente; las imágenes manuales existentes siguen funcionando.

## Endpoints y permisos

Policy API/Web: `CanManageCatalogs`, solo Administrador.

| Método | Ruta | Uso |
| --- | --- | --- |
| GET / POST | `/api/instituciones` | Lista / crear |
| GET | `/api/instituciones/{id}` | Detalle |
| GET / POST | `/api/instituciones/{id}/versiones` | Historial / agregar versión |
| POST | `/api/instituciones/{id}/estado` | Activar/desactivar |
| POST | `/api/instituciones/{id}/logo` | PNG + versión esperada; nueva versión |
| GET | `/api/instituciones/{id}/versiones/{numero}/logo` | Imagen histórica protegida |
| GET / POST | `/api/tipos-documento` | Lista / crear |
| GET | `/api/tipos-documento/{id}` | Detalle |
| GET / POST | `/api/tipos-documento/{id}/versiones` | Historial / agregar configuración |
| POST | `/api/tipos-documento/{id}/estado` | Activar/desactivar |

Se conservan `/api/catalogos/instituciones-versiones` y `/api/catalogos/tipos-documento` con `CanViewTemplates`: opciones activas mínimas para los roles autenticados, incluido el visor de Consulta. No exponen contactos, historial administrativo completo, rutas ni metadatos de Recurso. Validación pública continúa anónima por token/código seguro, fuera de estas policies. Toda escritura administrativa mantiene cookie Identity, roles, CORS y encabezado anti-CSRF `X-SistemaDocs-Request`.

Errores comprobados: 400 datos/prefijo/formato/logo/publicación inconsistente; 401 anónimo; 403 rol insuficiente o falta de encabezado; 404 inexistente; 409 inactivo, edición desactualizada o prefijo reservado.

## Pruebas locales y resultados

Evidencias privadas en `C:\Users\Jorge\Documents\SistemaDocumentos\Verificaciones\2026-09-28-instituciones`; no están en Git. Los scripts de `tests/Catalogos` sí se versionan, sin credenciales, imágenes ni tokens. Usan User Secrets y un manifest externo para no repetir emisiones al reejecutar.

| Suite | Resultado |
| --- | --- |
| catalogos-smoke.cjs | 67 verificaciones HTTP en reejecución, UI de creación e historial, logo, institución/prefijo versionados, individual/Excel/reemisión y rechazo de confirmación tras desactivar |
| security-errors.cjs | 137 comprobaciones; matriz de roles, datos inválidos, versiones/prefijos duplicados, publicación inconsistente, concurrencia y logout |
| persistence-ui.cjs | 57 verificaciones después de reiniciar API/Web; 15 documentos/PDF idénticos, catálogos, editor/filtros/variables, rutas y modales móviles; 0 errores JS |
| pdf-history-check.py | 15 PDF Carta de una página, 15 QR decodificados únicos/válidos, nombres institucionales correctos, ZIP de 5; 21 PDF previos idénticos al respaldo |
| CicloVida/lifecycle-smoke.cjs | 64 comprobaciones: cancelado, revocado, vencido, vigente, manual/QR, reemisión, sustitución, relaciones, auditoría e idempotencia; sin nuevas emisiones |
| Firmantes/security-errors.cjs | 83 comprobaciones, imágenes/recursos y firmas históricas; 36 documentos antes/después |
| Firmantes/editor-regression.cjs | Capas, bloqueo, visibilidad, tamaño/rotación, alineación, zoom, multiselección, grupos, duplicado/borrado, undo/redo, JSON y vista previa; navegación 200, sin errores JS |
| LotesExcel/security-smoke.cjs | 56 comprobaciones; 401/403, propiedad del lote/ZIP, 400/409, regresión |
| LotesExcel/browser-smoke.cjs, modo 5 | Reutiliza lote anterior, cinco éxitos/0 fallos, idempotencia sin generar volumen. Su métrica de duración acumulada no mide esta ejecución |
| ValidacionEstados | 8 casos + 16 transiciones + 19 pruebas de formato de folio |
| LotesExcel unitario | 13 pruebas de lectura/validación |

### Muestras y concurrencia

- Institución QA: **Instituto de Pruebas Documentales**, siglas IPD, versión 1; versión 2 **Instituto de Pruebas Documentales A.C.**; versión 3 añade logo QA, sin alterar 1/2.
- Constancia QA, clave CQA: configuración 1 prefijo CQA; configuración 2 nombre Constancia QA actualizada y prefijo CQAN.
- Reconocimiento QA, clave/prefijo RQA: contador independiente. Dos ediciones simultáneas con la misma versión esperada dieron 200 y 409 (solo una nueva versión).
- A: `CQA-2026-000001`; firma/institución original y hash PDF invariables tras todo el ciclo.
- Preparaciones simultáneas: `CQA-2026-000002`, `CQA-2026-000003`, `RQA-2026-000001`.
- B con institución versión 2: `CQA-2026-000004`.
- Preparado antes del cambio de prefijo, confirmado después: `CQA-2026-000005`, conserva configuración congelada.
- D con publicación nueva: `CQAN-2026-000006`.
- Excel de 5 filas: `CQAN-2026-000007` a `CQAN-2026-000011`, firmas y QR propios.
- Reemisión de A: `CQAN-2026-000012`, institución/configuración/nombramiento nuevo; A permanece vigente, relacionado e intacto.
- Dos confirmaciones PDF simultáneas: `CQAN-2026-000017` y `CQAN-2026-000018`, ambas 201 y documentos distintos. Los huecos 13–16 provienen de las preparaciones rechazadas por inactividad, no de documentos perdidos.
- Total: **15 emisiones QA nuevas**; ningún lote de 100 repetido. Permanece un borrador QA v99 sin publicar para errores de inactividad.

Se inspeccionaron visualmente PDF representativos histórico/nuevo/Excel/reemisión (texto, firma, sello, QR), pantallas de catálogo e historiales en escritorio y móvil. Se conservan capturas externas. Los datos de prueba no son una institución oficial.

Compilación final de `SistemaDocumentos.slnx`: **0 errores, 0 advertencias**. Migraciones aplicadas y sin diferencias pendientes de modelo EF. MySQL80 activo. En navegación automatizada demasiado rápida aparecieron avisos de conexión cancelada al abandonar solicitudes de datos; se repitió esperando a que terminara la carga y no aparecieron fallos de conexión. Solo permanece el aviso habitual de HTTPS al usar perfiles HTTP locales.

## Límites y operación

- Configurar la institución definitiva desde la nueva UI; no renombrar la versión histórica original ni considerar oficial la institución QA.
- Publicaciones antiguas conservan prefijo/nombre y versión institucional; para aplicar cambios hay que seleccionar/configurar/publicar una versión nueva.
- No hay activación programada por fecha, traslado de tipos entre instituciones ni importación automática de asociaciones históricas ambiguas.
- Formato controlado único; no se admiten `{AA}`, `{SIGLAS}` u orden libre en esta fase. El año lo determina UTC, no un valor escrito por el emisor.
- No hay endpoints de borrado. Los privilegios de administrador SQL externo quedan fuera de la inmutabilidad que garantiza la aplicación.
- App_Data y MySQL deben respaldarse conjuntamente. No hay transacción distribuida con el sistema de archivos; un apagado abrupto puede requerir reconciliar archivos huérfanos, como en el resto del almacenamiento actual.
- PDF sigue renderizándose en el navegador autenticado, no hay firma criptográfica/e.firma. Excel sigue requiriendo pestaña abierta. Logo semántico pendiente.
- QR `localhost` solo funciona desde la misma laptop; producción requiere URL HTTPS, almacenamiento compartido y endurecimiento correspondiente. No se cambió a IP/túnel ni se desplegó nada.
- No se implementaron móvil, correo/notificaciones, cancelación masiva, DNS/cloud ni otra fase.
