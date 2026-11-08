# Aislamiento institucional — SistemaDocs 1.0

Cada cuenta tiene como máximo una `InstitucionId`. Sin institución activa, el acceso documental se deniega. La excepción exige simultáneamente rol Administrador vigente y `AccesoGlobalInstitucional=true`, autorizado explícitamente. El rol por sí solo no concede lectura global ni gestión de usuarios o auditoría global.

La API carga el permiso desde MySQL en cada solicitud; no acepta la institución como contexto de autorización enviado por el cliente. Los filtros de consultas abarcan documentos/datos/emisiones, publicaciones/versiones/plantillas, instituciones, tipos, firmas/personas, recursos, relaciones e historial, operaciones de emisión y lotes. Las políticas existentes siguen exigiendo el rol correspondiente. Las importaciones Excel temporales se vinculan además al sello de seguridad y permiso institucional vigente.

El worker solo usa un contexto técnico para reclamar y mantener la cola. Para generar, abre otro contexto, carga la cuenta propietaria del lote y aplica sus permisos institucionales actuales. Una cuenta sin permiso no puede emitir. Los lotes que incluyen documentos sin clasificar o de otra institución quedan fuera de las consultas locales; no se exporta silenciosamente una selección parcial.

## Migraciones y activación

`PersistirOperacionesEmision` conserva cifrada la preparación y confirma su documento en la misma transacción de emisión. `AislamientoInstitucionalExplicito` añade campos nulos a documentos/operaciones y cuentas, y una autorización global inicialmente falsa. No clasifica documentos ni promueve administradores. Los registros históricos siguen nulos hasta revisión explícita.

Antes de activar una instalación existente: respaldar SQL, Storage y claves; restaurar el conjunto en QA; verificar sus hashes; probar migración y acceso de la cuenta administrativa elegida; mantener workers detenidos durante la transición. No ejecutar estos pasos contra bases protegidas durante pruebas.

Para autorizar un Administrador activo existente, el operador local establece `SISTEMADOCS_GLOBAL_ADMIN_ID` mediante su entorno seguro y ejecuta el comando `--sd-authorize-global-admin --confirm-global-access` con la configuración externa del entorno correcto. El comando comprueba el rol, no crea ni promueve cuentas, registra auditoría e invalida sesiones. `scripts/Installation/Invoke-ApiCommand.ps1 -Operation AuthorizeGlobal` ofrece esa operación explícita. La aplicación nunca lo ejecuta al arrancar.

El administrador global puede asignar una institución o retirar acceso en Usuarios. Cambiar asignación, autorización global o rol invalida sesiones. Se protege al último Administrador global activo frente a desactivación, pérdida del rol o retirada de su autorización global.

La clasificación histórica usa `POST /api/documentos/{id}/clasificacion`, exclusivamente para administradores globales. Exige institución elegida, motivo y confirmación; contrasta con el vínculo histórico de la publicación y rechaza discrepancias. No cambia folio, estado, datos, PDF ni firma. Un documento ya clasificado no se traslada a otra institución con esa operación.

La reversión de ambas migraciones incluye guardas: no se permite borrar la tabla con operaciones ni eliminar columnas que ya contienen clasificaciones/asignaciones/autorizaciones. Una reversión con datos requiere un plan revisado de preservación y recuperación, nunca una bajada automática.

## Validación pública

La consulta anónima es una excepción limitada por token/código aleatorio: devuelve estado, folio, fechas y metadatos públicos del documento; no entrega PDF, valores capturados, propietario ni identidad de firmantes. Un histórico sin clasificar conserva su estado legal y muestra «Pendiente de clasificación». No se infiere automáticamente una institución pública para ese registro.

## Evidencia y límites

La compilación no certifica aislamiento. La admisión exige pruebas HTTP con instituciones A/B, cuentas sin asignación, Administrador sin autorización global, administrador global, IDs directos, PDF, búsquedas, firmas/recursos, lotes/exportaciones, cambio de asignación y revocación de sesiones. La prueba de continuidad debe incluir inicio de sesión y cambio de contraseña, porque Identity puede guardar la cuenta durante ambos flujos. Los informes de QA identifican qué comprobaciones se ejecutaron realmente.
