# Usuarios, roles, seguridad de cuentas y auditoría central

## Auditoría y decisiones previas — 28 de septiembre de 2026

Inicio: develop limpio y sincronizado en `0ba8d0c349a3b5bf1039d3d0b1edc3de9a91d4f8`. Trabajo exclusivamente local, sin ramas nuevas, push ni cambios en main.

Identity utiliza ApplicationUser vacío sobre IdentityUser, UserManager/SignInManager y tablas estándar. API .NET 10 y Web MVC .NET 8 comparten cookie `.SistemaDocumentos.Auth` y Data Protection. Lockout: cinco fallos, 15 minutos. La política de contraseña era la predeterminada; no existían administración real, cambio obligatorio ni auditoría de acceso. Hay cuatro cuentas Development con un rol cada una y una cuenta técnica histórica sin contraseña. Usuarios Web era una maqueta con nombres/roles ficticios.

Riesgos detectados antes de implementar: la Web no consultaba revocación de la cookie; Identity puede conservar claims de rol hasta validar el stamp; el seed Development volvía a agregar roles a cuentas existentes; logout Web eliminaba la cookie sin registrar evento en la API. Se corrigieron sin crear sesiones paralelas ni tocar contraseñas existentes.

Bitacora ya registra firmantes, catálogos y ciclo de vida. Validacion conserva consultas públicas con identificador hash, mientras DocumentoEstadoHistorial, DocumentoRelacion y nombramientos conservan historiales específicos. Emisión/publicación tienen actor/fecha propios, pero no entrada general de Bitacora. La vista central combinará esas fuentes con consultas paginadas en servidor, sin duplicar eventos históricos ni devolver JSON crudo.

Decisiones:

- Reutilizar ApplicationUser: Activo, DebeCambiarPassword, CreadoEnUtc nullable para fechas antiguas desconocidas y UltimoAccesoUtc. No vincular Persona/Firmante automáticamente. No editar email ni borrar cuentas en esta fase.
- Un rol principal de los cuatro existentes; no expandir a combinaciones arbitrarias. La cuenta técnica histórica será no administrable y no habilitada para login.
- Contraseña temporal aleatoria criptográficamente, mostrada una vez, hash solo por Identity; cambio obligatorio antes de acceder a funciones privadas. Password policy nueva: mínimo 12 y los requisitos estándar de complejidad; no se cambian hashes existentes.
- Validar SecurityStamp/Activo en cada solicitud API y consultar `/api/auth/me` desde la validación de cookie Web. Revocación en la siguiente solicitud tras reset, desactivación o cambio de rol. Solicitudes que ya comenzaron pueden terminar; no se promete revocación retroactiva.
- Escrituras de cuentas serializadas con bloqueo MySQL y transacción; token de versión opaco protegido con Data Protection, sin exponer ConcurrencyStamp. Proteger al último Administrador activo y exigir confirmación de cambios administrativos; reset de la propia cuenta se sustituye por cambio de contraseña normal.
- Reutilizar Bitacora, añadir resultado consultable y snapshot de identificador del actor para nuevos eventos; no inventar snapshots anteriores. Detalle sanitizado por lista permitida, sin hashes/tokens/contraseñas ni JSON completo.
- Auditoría incluye Bitacora, Validacion, emisiones y publicaciones como fuentes virtuales; orden estable por fecha/fuente/ID y corte temporal conservado al paginar. Sin exportación, edición ni purga.

## Implementación final

### Cuenta y acceso

`UsuariosController`, `UsuariosService` y `AccountWriteLock` reutilizan UserManager, SignInManager y las tablas estándar. ApplicationUser incorpora `Activo` (predeterminado true), `DebeCambiarPassword`, `CreadoEnUtc` y `UltimoAccesoUtc`; ambas fechas son UTC y admiten null para datos históricos desconocidos. Se conserva la cuenta técnica histórica, inactiva y no administrable, sin agregar vínculos Persona/Firmante.

La contraseña temporal tiene 24 caracteres, mezcla criptográficamente mayúsculas/minúsculas/números/símbolos y solo se devuelve en la respuesta de creación o restablecimiento. Esas respuestas y páginas usan NoStore. El modal borra su valor al cerrarse; no usa localStorage, archivos ni Bitacora para conservarla. Si se pierde, se genera otra. El correo es inmutable en esta fase y no existe borrado físico.

El login mantiene cookie y lockout Identity: cinco fallos / 15 minutos, mensajes uniformes para correo inexistente, inactivo o password incorrecta. Un login correcto actualiza únicamente entonces UltimoAccesoUtc. Las cargas/refresh y los fallos no alteran esa fecha. Una cuenta temporal solo accede a `me`, cambio de contraseña y logout, además de las consultas explícitamente públicas. Intentar otra API devuelve 403 `password_change_required`; la Web redirige al cambio obligatorio.

El cambio propio exige contraseña actual, nueva diferente y confirmación. Se usa ChangePasswordAsync, se retira la bandera obligatoria y se entrega una cookie renovada; las demás sesiones pierden acceso. La política exige 12 caracteres y complejidad Identity. No se obliga a reemplazar las contraseñas Development preexistentes por cambiar esta política.

El reset de otra cuenta utiliza GeneratePasswordResetTokenAsync/ResetPasswordAsync, limpia el lockout, genera un nuevo temporal y exige cambio. No activa una cuenta desactivada ni expone el token. El reset propio se rechaza con 409 y se usa la pantalla de cambio normal. Activación/desactivación, rol y reset requieren `confirmado=true` y rotan SecurityStamp. API comprueba stamp/estado cada solicitud; Web verifica `/api/auth/me` antes de confiar en los claims. Si API no está disponible la Web no acepta permisos en caché y responde 503 en páginas privadas.

Las escrituras de cuentas usan una transacción MySQL y el bloqueo nombrado `SistemaDocumentos.usuarios` (espera máxima 10 s). Dentro del bloqueo se vuelve a verificar al actor Administrador y la versión del destino; así se coordina también la regla global del último admin. Dos cambios con la misma versión producen 200/409. El token opaco usa Data Protection: no devuelve el ConcurrencyStamp en claro. Correo repetido, versión obsoleta y eliminación del último Admin activo producen 409. Cambios sobre la propia cuenta, cuando hay otros admins, requieren confirmación; la UI redirige a login al revocar su propia sesión.

DevelopmentIdentitySeeder solo crea/asigna rol a cuentas ausentes configuradas en User Secrets. **Reiniciar no restablece roles, contraseñas ni estado de cuentas administradas.**

### Endpoints y pantallas

| Método / ruta API | Finalidad | Autorización |
|---|---|---|
| GET `/api/usuarios` | Buscar por correo, rol, activo; paginación 25/50/100 | CanManageUsers |
| GET `/api/usuarios/roles` | Cuatro roles permitidos | CanManageUsers |
| GET `/api/usuarios/{id}` | Detalle administrativo y versión opaca | CanManageUsers |
| POST `/api/usuarios` | Crear cuenta y mostrar temporal | CanManageUsers |
| POST `/api/usuarios/{id}/estado` | Activar/desactivar confirmado | CanManageUsers |
| POST `/api/usuarios/{id}/roles` | Sustituir rol principal confirmado | CanManageUsers |
| POST `/api/usuarios/{id}/restablecer-password` | Restablecer acceso de otro usuario | CanManageUsers |
| POST `/api/auth/cambiar-password` | Cambio propio actual/nueva/confirmación | Autenticado, incluso cambio obligatorio |
| GET `/api/auditoria` | Filtros, corte y paginación | CanViewAudit |
| GET `/api/auditoria/opciones` | Usuarios/acciones/entidades/resultados | CanViewAudit |
| GET `/api/auditoria/{fuente}/{id}` | Detalle permitido, sin JSON completo | CanViewAudit |

Se mantienen login, me y logout existentes. Las escrituras de cuentas exigen `X-SistemaDocs-Request: 1` y CORS permitido; formularios MVC usan antiforgery. No se agregó AllowAnonymous a CuentaController completo: solo login y página de acceso denegado son públicos dentro de ese controlador.

Pantallas: `/Usuarios`, `/Auditoria` y `/Cuenta/CambiarPassword`. Usuarios incluye historial administrativo, estado, fechas, rol, bloqueo temporal y confirmación. Auditoría se añade al sidebar solo para Admin; cambio propio para cualquier sesión. El acceso rápido del Dashboard abre el nuevo modal real. Rol inicial del formulario: Consulta. Las tablas tienen scroll horizontal local en móvil, los modales no exceden el viewport y los textos largos se ajustan. Se conserva el diseño institucional.

### Matriz de permisos conservada

| Función / policy | Administrador | Diseñador | Emisor | Consulta |
|---|---|---|---|---|
| Leer plantillas / CanViewTemplates | Sí | Sí | Sí | Sí |
| Editar/versionar/publicar / CanManageTemplates | Sí | Sí | No | No |
| Generar individual/Excel / CanIssueDocuments | Sí | No | Sí | No |
| Consultar documentos/PDF / CanViewDocuments | Sí | No | Sí | Sí |
| Opciones mínimas de firmas / CanSelectSigners | Sí | Sí | Sí | No |
| Administrar firmantes / CanManageSigners | Sí | No | No | No |
| Instituciones/tipos / CanManageCatalogs | Sí | No | No | No |
| Cancelar/revocar/reemitir / CanManageDocumentStatus | Sí | No | No | No |
| Usuarios / CanManageUsers | Sí | No | No | No |
| Auditoría / CanViewAudit | Sí | No | No | No |
| Configuración/OpenAPI / AdminOnly | Sí | No | No | No |
| Cambiar contraseña propia | Sí | Sí | Sí | Sí |

Validación documental pública continúa anónima. Lotes conservan restricción por propietario, incluida la consulta desde otra cuenta administradora; no se amplió ese permiso. API sin sesión: 401, rol no admitido: 403. La Web conserva el flujo MVC: redirección al login sin sesión o página Denegado (403) sin permiso.

### Auditoría central y privacidad

Consulta EF traducida a UNION ALL de Bitacora, Documento/EmisionDocumento, PublicacionPlantilla y Validacion. No se copian eventos ni se crean otra bitácora/tablas de sesiones. Los historiales específicos siguen intactos. Bitacora incorpora `Resultado` y `UsuarioIdentificador` (snapshot visible del actor para nuevos eventos); FK a usuario Restrict, sin cascadas. Emisiones/publicaciones se identifican por su fuente e ID. Los eventos antiguos sin snapshot usan el identificador actual con aviso en el detalle; no se inventa historia.

Eventos nuevos: LoginExitoso, LoginFallido, Logout, UsuarioCreado, UsuarioActivado, UsuarioDesactivado, UsuarioRolCambiado, UsuarioAccesoRestablecido, UsuarioPasswordCambiado. Se centralizan asimismo emisiones, publicaciones, consultas QR/manual, firmantes, catálogos y ciclo de vida. Login fallido conocido se vincula a su cuenta sin explicar el motivo públicamente; desconocido no guarda el correo arbitrario escrito. Las acciones rechazadas del ciclo de vida se clasifican Rechazado.

Filtros en servidor: desde/hasta UTC, usuario, acción, entidad, resultado y búsqueda en referencia/usuario/acción/entidad. Páginas 25/50/100; orden fecha descendente, fuente ascendente e ID descendente. El corte temporal se conserva al navegar y los filtros aplicados no cambian por editar el formulario hasta pulsar Aplicar. Detalle solo campos administrativos permitidos: no datos crudos, contraseñas, hashes, token QR/reset, cookies, cabeceras ni User Secrets. IP permanece en la bitácora interna sin mostrarla en el DTO por defecto. Auditoría no tiene POST/PUT/DELETE.

Índices añadidos a Bitacora: `(CreadoEn, Id)` y `(UsuarioId, CreadoEn, Id)`. El segundo sustituye al índice simple UsuarioId y se crea antes de retirarlo, conservando soporte a la FK; se mantiene `(Entidad, EntidadId, CreadoEn)`. Los filtros/subpáginas se ejecutan antes de materializar eventos.

### Migración y respaldo

Aplicada únicamente en MySQL local: `20260929014247_AddUsuariosAdministracionAuditoria`. Up añade campos/índices, marca la cuenta técnica histórica inactiva y reclasifica resultados rechazados ya conocidos. No elimina ni reescribe documentos, Identity previo, plantillas, firmantes, folios o archivos históricos. Down impide quitar automáticamente banderas/snapshots de seguridad: revertir exige restaurar conjuntamente MySQL/App_Data desde el respaldo aprobado.

Respaldos externos previos:

- `C:\Users\Jorge\Documents\SistemaDocumentos\RespaldosBD\sistema_documentos_pre-usuarios-auditoria_20260929-013126.sql`
- `C:\Users\Jorge\Documents\SistemaDocumentos\RespaldosBD\App_Data_pre-usuarios-auditoria_20260928-193127.zip`

Los nombres emplean UTC/local respectivamente. No se borraron otros respaldos. Comparación SHA-256: los 36 PDF históricos permanecen idénticos al ZIP previo.

## Pruebas verificadas — 28 de septiembre local / 29 UTC

- `tests/Usuarios/accounts-smoke.cjs`: 177 comprobaciones iniciales y 175 al repetir sin nueva emisión. Creación real desde la Web, temporal mostrado/borrado al cerrar, primer login y barrera de cambio obligatorio, cambio propio, último acceso, desactivar/reactivar, rol Emisor→Consulta→Diseñador→Emisor, reset, lockout, sesiones revocadas, DTO seguro, antiforgery, 401/403, 409 último admin y concurrencia 200/409, filtros/detalles/páginas de auditoría, navegación y móvil. Sin errores JS. Resultado reproducible en `accounts-result.json` fuera del repo.
- Una única emisión QA nueva desde la cuenta creada: `CQAN-2026-000019`, Documento 170. PDF real accesible autorizado, validación pública manual y QR por API. Repetir la prueba conserva ese documento mediante manifiesto. Sin pruebas de volumen.
- `tests/Usuarios/persistence-ui.cjs`: 22 comprobaciones tras reinicio; cuenta/rol/estado/último acceso/auditoría/PDF/QR/código conservados; creación inactiva respetada; segundo Admin no puede autodesactivarse sin confirmación (400), sí confirmado (200) y su sesión deja de autorizar (401). Admin original sigue activo. Paginación con filtros/corte estables, modales móvil, password inputs y logout/CSRF. Sin errores JS. Repetido el 29 de septiembre con servicios recién iniciados: 18 comprobaciones correctas, al omitir las cuatro operaciones de limpieza QA que ya se habían completado.
- Dos cuentas Emisor de ejecuciones QA interrumpidas se conservaron históricamente, se les rotó la contraseña y quedaron inactivas. Admin QA termina inactivo. Emisor QA principal conserva su rol y documento; sus contraseñas aleatorias no están guardadas: usar restablecimiento si se desea entrar. Las cuatro cuentas Development existentes y sus secretos no fueron modificados.
- Ciclo de vida: 64 comprobaciones; cancelación, revocación, sustitución/reemisión, idempotencia, QR y PDF históricos. `persistence-ui` prepare→reinicio→verify pasó con una preparación vigente: recuperación idéntica, mismo sustituto sin duplicar, Excel de 5 filas solo preview y modales móviles.
- Catálogos: 57 comprobaciones posteriores al reinicio; 15 documentos/PDF idénticos, 3 versiones institucionales/2 de tipo, editor con origen y variables correctos, pantallas y modales móviles.
- Editor: mover/redimensionar proporcional/rotar, bloqueo, visibilidad, alineación, zoom, selección múltiple, grupos, duplicado/eliminación, undo/redo, JSON y vista previa; sin errores JS ni escrituras de diseños históricos.
- Lotes: 56 comprobaciones de seguridad; 401/403, aislamiento por propietario, errores e idempotencia. Lote de 5 ya existente reabierto, ZIP y reintentos correctos; cero emisiones nuevas. El tiempo acumulado que imprime ese script reutilizado no es un benchmark de esta fase.
- Pruebas aisladas: 8 estados de validación, 16 transiciones, 19 folios y 13 controles Excel. Solución completa: 0 errores/0 advertencias. Migración aplicada y EF sin cambios de modelo pendientes.

Evidencias sin contraseñas/cookies en `C:\Users\Jorge\Documents\SistemaDocumentos\Verificaciones\2026-09-28-usuarios`: manifiesto, resultados JSON, PDF QA y capturas desktop/móvil. No se incluyen en Git. Durante desarrollo se corrigió una incompatibilidad C# 14/EF 9 (`Contains` sobre Span en expresión), se ajustaron esperas del smoke a la animación del modal y se repitieron las pruebas hasta obtener resultados correctos.

## Limitaciones deliberadas

- No email, recuperación por correo, MFA, OAuth/SSO, despliegue, exportación ni purga de auditoría. Un Administrador autorizado entrega el temporal por un canal privado. HTTPS sigue siendo obligatorio antes de producción; localhost solo es accesible desde esta computadora.
- No edición de email/nombre de cuenta ni múltiples roles en la UI; no borrado de usuarios ni asociación artificial a Persona. Creación/último acceso antiguos desconocidos se muestran Sin registro.
- Invalidación efectiva en la siguiente solicitud; operaciones ya autorizadas/en curso pueden terminar. Dependencia de API al validar cookies Web; hay respuesta 503 si no se puede comprobar acceso. No se construyó otro sistema de sesiones.
- El bloqueo transaccional serializa escrituras de cuenta, incluidos login/logout. Apropiado para esta etapa local, debe medirse y optimizarse antes de escalar. El login mantiene rate limiting; no se amplió el sistema de prevención de abuso.
- Snapshots de actor son prospectivos en Bitacora; emisiones/publicaciones antiguas consultan su usuario existente, cuyo correo no se edita en esta fase. Auditoría es inmutable por API/UI, no prueba criptográfica contra un administrador directo de MySQL.
- Paginación por offset/corte temporal adecuada para la etapa actual. Transacciones iniciadas antes del corte y confirmadas después podrían incorporarse posteriormente; no es un snapshot transaccional duradero entre peticiones. No se promete estabilidad bajo importaciones/backfill externos de historia.
- Permanece el renderizado PDF cliente y los demás pendientes documentales previos. No se inició ninguna fase adicional.

## Git

Trabajo y commits exclusivamente locales sobre develop, derivados de `0ba8d0c349a3b5bf1039d3d0b1edc3de9a91d4f8`. Sin push/PR, ramas nuevas ni modificaciones a main. App_Data, secretos, respaldo SQL/ZIP, PDF, Excel y capturas quedan fuera de los commits. No publicar sin autorización nueva.
