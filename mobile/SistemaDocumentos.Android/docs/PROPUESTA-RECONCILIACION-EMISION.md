> Actualización de estado (8 noviembre 2026): la autorización posterior del usuario permitió implementar y probar la recuperación persistente. Consulta [RECUPERACION-EMISION-1.0.md](RECUPERACION-EMISION-1.0.md). El texto siguiente se conserva como propuesta histórica y no describe el estado actual.

# Propuesta: reconciliación e idempotencia persistente de emisión

Estado: **documentada, sin autorización de implementación**. No forma parte del código aplicado en el lote 1 del 15 de octubre de 2026. No se crearon tablas, migraciones, endpoints ni se modificaron los contratos API.

## Problema que sigue abierto

El servidor conserva preparación y replay de emisión individual en memoria. El cliente puede perder la respuesta después de que se haya confirmado la transacción. Una consulta sin coincidencias, un 404 de preparación, un timeout o el reinicio del servidor no demuestran que la emisión no ocurrió.

El bloqueo preventivo local del lote 1 impide nuevas emisiones desde esa instalación mientras el resultado no está resuelto, pero no consulta ni recupera el resultado. No debe borrarse para “volver a probar”. Tampoco puede resolver por sí solo concurrencia entre dispositivos.

## Contrato propuesto para una fase autorizada

1. El cliente crea una identidad de operación antes del primer intento y conserva de forma cifrada los datos mínimos para reconciliarla, vinculados al origen y usuario. No se reutiliza para otro contenido.
2. La API registra una operación persistente con identificador, usuario, huella de solicitud normalizada, preparación/vencimiento y estado. Debe existir una restricción única que arbitre concurrencia en MySQL.
3. El resultado de emisión y el vínculo operación-documento se confirman en la misma transacción. Repetir la misma operación devuelve el mismo documento; reutilizar su identidad para otro contenido devuelve conflicto.
4. Un endpoint autenticado permite consultar el estado y el documento resultante. La propiedad, rol y no enumeración se comprueban en servidor. No revela valores de plantillas, tokens QR, datos de otros usuarios ni rutas privadas.
5. Estados distinguibles: no recibida de forma comprobable, preparada, en curso, confirmada, rechazada sin emisión y pendiente de revisión. “No encontrada” no autoriza automáticamente una nueva emisión mientras no exista evidencia concluyente.
6. Android solo libera su bloqueo después de un resultado autoritativo vinculado a esa operación. La salida de sesión limpia los datos visibles y credenciales, pero no convierte una operación incierta en fallida. Debe definirse cómo reanudar con el mismo usuario y cómo revisar administrativamente un caso sin una sesión válida.
7. Definir retención, expiración, revocación de usuario/rol, cambios de plantilla y recuperación de una transacción interrumpida sin romper el historial ni regenerar PDFs ya emitidos.

Requiere autorización expresa por implicar persistencia y un cambio de contrato. Antes de implementarlo se deberán acordar la ruta/versión del endpoint, campos exactos, migración, comportamiento transaccional y compatibilidad con Web y lotes existentes. No se usará la candidata limpia para desarrollarlo.

## Validación propuesta, todavía no ejecutada

Crear exclusivamente una base QA y storage nuevos, usuario MySQL sin permisos sobre las bases protegidas y claves propias; probar primero el rechazo de configuraciones protegidas y la correspondencia entre proceso, endpoint y configuración efectiva.

Casos: doble toque, dos clientes con la misma operación, respuesta perdida antes/después del commit, muerte de proceso Android, reinicio API, reintento idéntico y alterado, operación de otro usuario, cambio de rol, firma/plantilla desactivada, falla de storage y reconciliación con resultado confirmado. Exigir un documento por identidad de operación y ausencia de escrituras en principal/candidata.

No activar servicios existentes, no publicar constancias de prueba ni borrar datos para repetir los casos. Los informes no contendrán contraseñas ni tokens.
