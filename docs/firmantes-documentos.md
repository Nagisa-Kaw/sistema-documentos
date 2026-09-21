# Firmantes institucionales: etapa funcional integrada en develop

Fecha de verificación: 21 de septiembre de 2026.
Rama de origen: `feature/firmantes-documentos`, basada en `develop` estable `3d28f75930c53407f0356f3d32ca70342b438d1a`.
Integrada en `develop` el 21 de septiembre de 2026 mediante merge normal, sin conflictos y con autorización expresa para publicar develop. No se integró en main. La ejecución, MySQL, App_Data y las evidencias continúan locales; publicar el código no despliega el sistema ni sube los datos.

## Alcance y distinciones

- **Imagen decorativa:** firma/sello cargado manualmente como imagen en el editor. No acredita autorización institucional ni crea DocumentoFirma.
- **Firmante institucional:** nombramiento histórico de una persona, cargo, versión institucional, vigencia y versiones de firma visual.
- **Firma aplicada:** relación histórica creada al emitir un documento desde una publicación que declara un espacio institucional.

Es una **firma visual/institucional controlada**. No es firma electrónica avanzada, firma criptográfica, e.firma/FIEL, X.509, PKI ni sellado de tiempo. No demuestra por sí sola consentimiento jurídico ni integridad criptográfica del contenido firmado.

## Modelo y coherencia con 3FN

Se inspeccionaron EF, migraciones, tablas locales y el modelo refinado `SistemaDocumentos_3FN_Mejorada.mwb` con `01_crear_bd.sql`. Los conceptos Persona, PersonaVersion, Firmante, Firma, DocumentoFirma y Bitacora ya estaban contemplados en ese modelo, pero no implementados en el esquema de la aplicación. Se reutilizan InstitucionVersion y Recurso; no se duplicaron.

| Entidad/tabla nueva | Estructura y responsabilidad |
| --- | --- |
| Persona | Id y CreadoEn; identidad estable |
| PersonaVersion | Id, PersonaId, Numero, Nombre, apellidos, Tratamiento opcional, CreadoEn; datos personales inmutables |
| Firmante | Id, PersonaVersionId, InstitucionVersionId, Cargo, Inicio, Fin opcional, Activo, CreadoEn; nombramiento |
| Firma | Id, FirmanteId, Numero, RecursoId, SelloRecursoId opcional, CreadoEn; imagen/sello versionados |
| PlantillaFirmante | Clave PlantillaVersionId + Marcador, FirmaId y Orden; asignación congelada al publicar |
| DocumentoFirma | Clave DocumentoId + Marcador, FirmaId, Orden y AplicadoEn UTC; firma exacta aplicada |
| Bitacora | UsuarioId, acción, entidad/id, fecha UTC, IP, detalle opcional y datos anteriores/nuevos JSON |

La cadena `DocumentoFirma -> Firma -> Firmante -> PersonaVersion / InstitucionVersion` conserva el historial sin copiar nombre, cargo, institución o URI redundantes en cada documento. Las dependencias descriptivas permanecen en su entidad versionada: snapshot normalizado compatible con 3FN. Las restricciones únicas impiden repetir número de versión por persona/firmante, identificador de espacio u orden dentro de una plantilla/documento. Las FK nuevas usan Restrict; no existe endpoint DELETE de firmantes.

Adaptaciones al modelo de referencia: se agregó Tratamiento, estado operativo y fecha de creación del nombramiento, numeración de imágenes, sello opcional, identificador estable/fecha aplicada del espacio y la asociación PlantillaFirmante. No se introdujo FirmanteVersion redundante: cada Firmante es un nombramiento histórico ligado a PersonaVersion. La vigencia reside en Firmante; PersonaVersion usa número y fecha de creación. Los campos de contacto ajenos a esta fase no se implementaron.

### Versionado y reemplazo

Editar nombre/cargo/institución crea otra PersonaVersion y otro Firmante para la misma Persona; no sobrescribe el nombramiento antiguo. Cambiar la imagen crea otra Firma y nuevos recursos; no sustituye archivos anteriores. Solo Activo y Fin son operativos mutables.

El reemplazo exige nombramientos activos, mismo cargo e institución lógica, fecha de hoy o futura, nuevo Inicio igual a esa fecha y firma disponible. Cierra el anterior el día previo. No puede extender una vigencia ya terminada. Las fechas se evalúan en UTC y Fin es inclusiva. Crear una nueva versión personal no cierra automáticamente otros nombramientos: se usa el reemplazo explícito.

La selección inicial es **fija por FirmaId**, no "la última imagen" ni "cualquiera con este cargo". Una publicación antigua sigue fijada a su firma original. Si el nombramiento vence, sus nuevas emisiones se rechazan; no se cambia silenciosamente a otra persona. Para usar un nuevo firmante se crea/publica otra versión de plantilla. El modo dinámico por cargo queda pendiente y se rechaza explícitamente por ahora.

## Almacenamiento y seguridad de imágenes

Archivos en `backend/SistemaDocumentos.Api/App_Data/recursos/firmas/<nombre-aleatorio>.png|jpg`. Recurso conserva URI relativa, MIME, bytes, SHA-256, nombre original saneado y fecha. No hay BLOB ni copias en wwwroot. App_Data continúa ignorada por Git.

- PNG o JPEG, máximo 2 MB por archivo; firma y sello por separado.
- Hasta 4096 píxeles por lado y 8 millones de píxeles.
- Extensión y MIME coincidentes; cabecera y estructura verificadas. PNG valida longitud/CRC de chunks, IHDR/IDAT/IEND; JPEG verifica marcadores/dimensiones/scan/final.
- Rutas internas restringidas a nombres aleatorios; no se aceptan rutas proporcionadas por el cliente.
- Lectura comprueba existencia, tamaño y SHA contra Recurso.
- El endpoint de original requiere Administrador y responde `no-store, private` y `nosniff`.

Es validación estructural, no un decodificador completo ni antivirus. Antes de exponer la carga a un entorno no confiable conviene decodificar/re-encodear con una biblioteca mantenida y añadir análisis antimalware. WEBP no se admite en este módulo. Se recomienda PNG transparente.

Los usuarios autorizados para emitir reciben el diseño resuelto con los bytes necesarios para renderizar: esta arquitectura no constituye DRM ni impide extraer una firma visible del PDF. No se afirma que la imagen sea inaccesible para un emisor autorizado.

## Interfaz y editor

`/Firmantes`, visible en sidebar solo para Administrador: listado, vigencia, estado, miniatura autorizada, detalle/historial, alta, edición creando versión, activación/desactivación, nueva imagen/sello y reemplazo controlado. Tablas con desplazamiento horizontal en móvil.

El editor incluye la categoría **Firmante institucional**. Su elemento serializable es un Group con `data.kind = "firmante"`, `modo = "fijo"`, identificador estable (ejemplo `FIRMA_DIRECTOR`) y FirmaId. Permite mostrar/ocultar firma, nombre, cargo, institución y sello; configurar tamaño de texto y color. Hasta 12 espacios por documento.

El marcador se mueve, escala proporcionalmente, rota, bloquea y oculta mediante las herramientas existentes. Conserva capas, selección múltiple, agrupación externa, alineación, zoom y undo/redo. No se descompone su grupo interno porque se perdería la referencia controlada. Duplicar renueva identificador y nombre de capa, también dentro de grupos. El JSON del editor contiene la referencia y una representación indicativa, **no el original de la firma**.

Vista previa y PDF de diseño muestran un marcador informativo. La firma real se incorpora en la emisión autorizada; no se promete una vista previa de la firma real dentro del editor para Diseñador. Antes de publicar se valida configuración, unicidad, existencia, institución, estado, vigencia y recursos. La publicación y sus asociaciones se guardan juntas.

## Emisión individual, Excel y atomicidad

DocumentosService, compartido por emisión individual y LotesService, resuelve los marcadores en servidor. Sustituye sus componentes por la firma/sello y los textos obtenidos de las versiones referenciadas; no confía en los textos/imágenes indicativos del editor. Mantiene el transform del grupo y preserva la proporción de las imágenes internas.

Al confirmar vuelve a comprobar asignaciones, recursos y vigencia, bloqueando los nombramientos en orden estable dentro de la transacción. Documento, DocumentoDato, EmisionDocumento, Recurso PDF, DocumentoFirma y asociación a fila del lote se confirman conjuntamente. Una desactivación posterior a preparar pero anterior a confirmar causa rechazo sin documento parcial. Plantillas sin firmantes mantienen asociaciones vacías y el flujo anterior.

Se conserva la arquitectura híbrida: el navegador renderiza el PDF preparado por la API y lo entrega al servidor. La validación del PDF existente no demuestra criptográficamente que sus píxeles coincidan con el diseño preparado; un emisor malicioso requiere una fase de endurecimiento con renderizado/verificación del lado servidor. No debe presentarse esta fase como garantía antifalsificación.

MySQL y el sistema de archivos no comparten una transacción distribuida. Se mantiene la compensación de errores del flujo existente; un apagado abrupto puede requerir conciliación de recursos. Folios reservados por preparaciones fallidas pueden dejar huecos, sin duplicados. No se renumeran.

## Endpoints y autorización

| Método/ruta | Acceso / función |
| --- | --- |
| GET/POST `/api/firmantes` | Administrador; lista/alta |
| GET `/api/firmantes/{id}` | Administrador; detalle |
| GET `/api/firmantes/{id}/historial` | Administrador; versiones de la misma persona |
| POST `/api/firmantes/{id}/versiones` | Administrador; nuevo nombramiento/version personal |
| PUT `/api/firmantes/{id}/estado` | Administrador; activar/desactivar |
| POST `/api/firmantes/{id}/firmas` | Administrador; multipart archivo y sello opcional |
| POST `/api/firmantes/{id}/reemplazar` | Administrador; reemplazo hacia futuro |
| GET `/api/firmantes/firmas/{id}/imagen?sello=false` | Administrador; original protegido; sello=true para sello |
| GET `/api/firmantes/opciones` | Administrador, Diseñador, Emisor; opciones mínimas, sin imagen/ruta |
| GET `/api/documentos/{id}/firmas` | CanViewDocuments: Administrador, Emisor, Consulta; historial aplicado sin archivos/rutas |

Policies nuevas: `CanManageSigners` y `CanSelectSigners`. La Web usa CanManageSigners para la sección administrativa. Se conservan CanManageTemplates, CanIssueDocuments y CanViewDocuments. Las escrituras utilizan el encabezado administrativo y las protecciones de sesión/CORS existentes. No se agregó ningún endpoint anónimo.

La validación pública conserva su DTO: no muestra firmantes ni expone catálogo, IDs de firma, recursos originales, rutas o hashes. QR/código de documentos históricos siguen validando. Identity/User Secrets no cambian. `localhost` continúa limitado a esta computadora; producción requiere HTTPS y configuración pública adecuada.

Bitacora implementa la auditoría administrativa prevista en el modelo, distinta del registro de consultas públicas Validacion. Registra alta, versión personal, imagen nueva, activación/desactivación y reemplazo en la misma transacción; sin bytes de imagen ni credenciales.

## Migración y respaldo

Migración local: `20260921143850_AddFirmantesInstitucionales`.
Up revisado: crea únicamente las siete tablas, sus índices, restricciones y FK; no altera ni elimina tablas de Identity, documentos o plantillas existentes. Aplicada solamente a MySQL local `sistema_documentos`. EF no detecta cambios pendientes del modelo; las seis migraciones están aplicadas.

Respaldos previos, fuera del repositorio:

- `C:\Users\Jorge\Documents\SistemaDocumentos\RespaldosBD\sistema_documentos_pre_firmantes_20260921-082642.sql`
- `C:\Users\Jorge\Documents\SistemaDocumentos\RespaldosBD\App_Data_pre_firmantes_20260921-082642.zip`

Se conserva la versión institucional existente «Institución por configurar». No se inventó un nombre oficial ni se modificó esa versión compartida. Debe configurarse una versión institucional real y usarse en nuevos nombramientos/plantillas antes de producción.

## Pruebas y evidencias

Credenciales únicamente en User Secrets; sesiones Administrador y Emisor para el flujo y los cuatro roles más anónimo para autorización. Persona QA, firma gráfica y sello marcados NO OFICIAL.

| Muestra | Resultado |
| --- | --- |
| Documento A, id 144, `CONSTANCIA-2026-000139` | Publicación 4, Firma 1, PersonaVersion 1; imagen azul y nombre anterior |
| Documento B, id 145, `CONSTANCIA-2026-000140` | Publicación 5, Firma 3, PersonaVersion 2; imagen verde y nombre actualizado |
| Lote `e5f8519f-9852-4fda-b03a-f0140699608b` | 5 éxitos, folios `000141` a `000145`, Firma 3 en las cinco emisiones |
| Regresión sin firmantes, id 151, `CONSTANCIA-2026-000148` | Una emisión desde la publicación anterior; PDF autorizado y recarga correctos, cero DocumentoFirma |

SHA-256 del PDF A **antes y después**, idéntico:

`abc483dafc5858f9caa836136e831f3ce5cdbc63c3fe014cd54e51180873511f`

Resultados verificados:

- Siete emisiones con Documento, DocumentoDato, EmisionDocumento, Recurso y DocumentoFirma exactos; sin huérfanos.
- Siete PDF Carta, una página, inspeccionados visualmente: firma/sello legibles, transparencia y proporción correctas, sin recortes ni solapamiento en los diseños QA.
- Siete QR leídos desde las imágenes renderizadas, diferentes, con folio correspondiente y validación pública anónima correcta; códigos manuales correctos.
- PDF A y su historial no cambian tras nueva imagen, nueva PersonaVersion y reemplazo. Los **10 PDF preexistentes** coinciden por SHA con el ZIP anterior a esta fase.
- API/Web reiniciadas y prueba histórica/lote repetida sin nuevas emisiones; PDF, historial, códigos y ZIP persistentes.
- Seguridad: última ejecución 83 comprobaciones, incluyendo rechazo del reemplazo que extendería un nombramiento terminado; 18 documentos antes y después, sin nuevas emisiones por pruebas negativas. Catálogo/originales/modificaciones: anónimo 401; Diseñador, Emisor y Consulta 403. Opciones: Admin/Diseñador/Emisor 200, Consulta 403. Originales Admin 200. Escritura sin encabezado 403.
- Inactivo, fuera de vigencia, recurso ausente, referencia inexistente, marcador duplicado/sin configurar/modo no soportado, MIME/extensión inválidos y archivo excesivo rechazados. La prueba de desactivación entre preparar/confirmar no deja documento parcial.
- 56 comprobaciones de regresión HTTP/Identity/Excel/ZIP y permisos; 13 aisladas de Excel/validación; 8 de estados públicos.
- Lote anterior de cinco reutilizado: doble creación, doble confirmación y reintento devuelven lo ya existente, sin emitir volumen adicional.
- Editor: escala proporcional, rotación, bloqueo, visibilidad, selección Shift, agrupación/desagrupación externa, alineación, duplicado/eliminación, undo/redo, zoom, JSON roundtrip y vista previa; sin errores JS. Dashboard, Documentos, Usuarios, Validación, Configuración, Plantillas, Masiva y Firmantes accesibles con sesión apropiada.
- Compilación de solución: 0 errores y 0 advertencias.

Correcciones durante QA: se evitó que la carga asíncrona del detalle borrara un archivo recién seleccionado; se actualizan identificador/nombre visibles al duplicar; se preserva proporción en las propiedades del marcador; se mejora la tabla de historial móvil; se tolera metadata JSON ajena al módulo sin asumir objetos; se impide extender un nombramiento terminado al reemplazar.

Evidencias, PDFs, imágenes, ZIP, JSON de prueba y manifest de identificadores permanecen fuera de Git:
`C:\Users\Jorge\Documents\SistemaDocumentos\Verificaciones\2026-09-21-firmantes`.
No se eliminaron documentos históricos ni respaldos. El borrador QA de errores queda sin publicar; las publicaciones QA 1/2 se conservan.

### Repetición de pruebas

Scripts versionados en `tests/Firmantes`: `signers-smoke.cjs`, `security-errors.cjs`, `editor-regression.cjs`, `pdf-check.py`, `history-audit.py`. Requieren servicios locales, cuentas Development en User Secrets, Playwright/Chrome y, para PDF/QR, Poppler/Python con pypdf, OpenCV y zxingcpp. No agregan estas herramientas al producto. El primer smoke crea muestras QA; no ejecutarlo contra producción. Usar el mismo directorio/manifest para no duplicarlas. Las pruebas de errores restauran estado/recursos en finally.

## Pendientes expresos

Selección dinámica por cargo, firma criptográfica, certificados, consentimiento/firma avanzada, almacenamiento compartido, ejecución desatendida de lotes, despliegue y endurecimiento del renderizado quedan fuera de esta fase. La vista previa del editor es indicativa; la comprobación final se hace sobre el PDF emitido. No hay borrado de historial, ni reasignación silenciosa de publicaciones. No se inició correo, nube, app móvil ni captura de firma desde teléfono.
