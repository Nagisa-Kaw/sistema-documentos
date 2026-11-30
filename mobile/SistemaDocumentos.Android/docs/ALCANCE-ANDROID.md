# Alcance funcional Android

Inventario revisado el 13 de noviembre de 2026. Este documento describe el código y los contratos; los resultados de cada ejecución y los hashes de los APK deben acompañar al candidato. No equivale a certificación de producción ni de todos los modelos Android.

## Pantallas y contratos

| Pantalla / flujo | Contrato API | Alcance Android |
|---|---|---|
| Conexión e inicio de sesión | `POST api/mobile/auth/login`, `refresh`; `GET me` | HTTPS estricto, tokens en Keystore, restauración, error/reintento de conexión, contraseña sin serializar en estado de Activity. |
| Perfil y contraseña | `GET me`; `POST cambiar-password`, `logout` | Roles y contexto institucional que informa la API; cambio obligatorio y voluntario; cierre local aun si falla la revocación remota. Logout y contraseña revocan sesiones según el contrato del servidor. |
| Inicio / Estadísticas | `GET api/estadisticas/dashboard` | Resumen, actividad, últimos documentos, grupos y año opcional. No se inventa una estadística ausente. El refresco conserva el filtro aplicado. |
| Documentos | `GET api/documentos/buscar` | Nombre, folio, curso, evento, año, firmante, lote, fecha, tipo, institución, estado, paginación y limpiar filtros. Fechas/UUID inválidos se rechazan localmente. |
| Detalle | `GET api/documentos/{id}`, `/firmas` | Datos, vigencia y firmas históricas. Un fallo de metadatos auxiliares conserva el documento autorizado y distingue firmas pendientes de firmas inexistentes. |
| PDF | `GET api/documentos/{id}/pdf` | Descarga privada acotada, páginas, ampliación hasta 300%, selector de guardado y compartir mediante FileProvider. No requiere acceso general al almacenamiento. |
| Generar | `GET publicaciones`; `POST preparar`, `generar` | Plantillas publicadas, variables manuales tipadas, revisión y confirmación explícita. La API calcula PDF, folio y QR. Sin edición de plantillas en Android. |
| Recuperar emisión | `POST operaciones/{id}/reconciliar` | Operación cifrada persistente independiente de sesión, mismo ID de preparación, reintentos acotados, bloqueo ante resultado incierto y sin nueva emisión por timeout. |
| Lotes / Detalle del lote | `GET lotes`, `/{id}/estado`; acciones autorizadas | Seguimiento y filas paginadas, actualización periódica y manual; pausar, reanudar, cancelar o reintentar con confirmación. La API verifica permisos y estado. |
| Escanear / validar | `GET api/validacion/documentos/{token}`, `/codigos/{codigo}` | Cámara con permiso, recuperación desde Ajustes, código manual o URL del QR. Solo acepta estructura/servidor permitido; no navega enlaces externos. Búsqueda por folio requiere sesión de consulta. |
| Firmantes | `GET api/firmantes`, recursos de firma, cambio de estado | Administrador autorizado: consulta, imagen privada y activación/desactivación confirmada. No reemplaza la gestión completa de firmas/versiones de Web. |

## Cambios funcionales de esta revisión

- Perfil recibe `institucionId` y `accesoGlobalInstitucional` opcionales del contrato de cuenta actual, sin migración de base. Una API anterior queda identificada como contexto desconocido; no se deduce acceso global. Cuando la API informa falta de asignación, los menús privados se ocultan. El servidor sigue siendo la autoridad de autorización.
- El PDF puede guardarse con Storage Access Framework, además de compartirse; la autorización y el ámbito privado se comprueban otra vez al volver del selector. La app informa que las copias exportadas permanecen fuera de su caché.
- Navegación de retorno visible, fin del modo público al volver a Inicio, limpieza de filtros, refresco del dashboard conservando año y recuperación manual del seguimiento de lote tras error.
- Mensajes anunciados como región accesible, indicaciones de contraseña, permiso LAN explícito en API 37 y recuperación de cámara denegada. No se modifica la confianza TLS ni se instala una CA en el sistema del usuario.

## Operaciones que permanecen en Web

El editor de plantillas y oficios, publicación/versionado, diseño de firmas y sellos, alta/asignación institucional de usuarios, auditoría administrativa completa, importación/mapeo de Excel para crear lotes, ZIP y exportaciones administrativas continúan en Web. No se consideran automáticamente funciones móviles obligatorias por existir un endpoint. Llevar alguna a Android requiere definir su interacción, volumen esperado y criterios de aceptación.

## Límites operativos

- La consulta y emisión requieren API disponible. No existe réplica documental offline ni cola automática para emitir sin conexión. Una confirmación incierta se reconcilia antes de permitir otra emisión.
- La autenticación no permite usar la base habitual para QA. Las pruebas de emisión necesitan datos ficticios, usuario SQL limitado y almacenamiento/claves aislados.
- Una prueba física por USB acredita ese transporte y dispositivo. No acredita LAN, Internet, todos los permisos de API 37 en un teléfono físico ni distribución pública.
- Una compilación Release sin firma no es un paquete de distribución. La firma, custodia de claves, infraestructura HTTPS accesible y canal de entrega deben acordarse antes de publicar.
- Las firmas/sellos son recursos visuales del servidor; no se afirma una firma criptográfica/PKI.

Referencias oficiales: [permiso de red local](https://developer.android.com/privacy-and-security/local-network-permission), [selector y guardado de documentos](https://developer.android.com/training/data-storage/shared/documents-files).
