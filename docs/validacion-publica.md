# Validación pública de documentos (rama local)

Esta etapa añade consulta anónima y de solo lectura mediante el token QR o el código de validación. El QR generado por una plantilla debe apuntar a `/Validacion/Documento/{token}`. La página consulta la API y muestra únicamente el resultado, folio, institución, tipo, fecha de emisión y vigencia. No incluye beneficiario, IDs internos, rutas, usuarios ni datos de seguridad.

## Endpoints

- `GET /api/validacion/documentos/{token}`: busca exactamente el token aleatorio de 64 caracteres hexadecimales.
- `GET /api/validacion/codigos/{codigo}`: busca exactamente el código aleatorio de 48 caracteres hexadecimales.
- `GET /Validacion/Documento/{token}`: resultado institucional público, sin navegación administrativa.
- `GET /Validacion` y `POST /Validacion`: formulario de consulta manual. El código va en el cuerpo del POST con antifalsificación, no en el historial del navegador.

Un identificador inexistente o mal formado produce `NoEncontrado` sin sugerir coincidencias parciales. Para una emisión localizada, el estado es `Valido`, `Vencido`, `Cancelado` o `Revocado`. La fecha de vencimiento se evalúa al momento de consultar; desactivar una publicación de plantilla no invalida por sí mismo documentos ya emitidos. La respuesta no permite editar ni descargar archivos.

## Auditoría y seguridad

La migración `AddValidacionPublica` crea la tabla `Validacion` y amplía la restricción de estado de `Documento` para admitir `REVOCADO`, sin borrar datos ni modificar Identity. Se guarda fecha UTC, resultado, método QR/código, referencia opcional al documento, IP y User-Agent truncado. El identificador consultado se almacena solo como SHA-256 con prefijo de método; no se copia el token en claro. La Web limita las consultas a 30 por minuto por visitante; la API también limita llamadas directas a 30 por minuto por IP (300 para la conexión local de la Web). Ambas devuelven 429 al excederlo. No se confían encabezados de IP reenviados sin configuración de proxy.

Antes de aplicar la migración se respaldaron MySQL y `App_Data` fuera de Git, bajo `C:\Users\Jorge\Documents\SistemaDocumentos\RespaldosBD`. No se publican estos respaldos ni los archivos reales de plantillas/documentos.

## Límite de los PDF históricos

Las constancias existentes de Elena García y Miguel Santos fueron generadas con una plantilla de texto que no contiene un objeto `{{QR}}`; sus PDF almacenados no muestran un QR impreso. Sus tokens y códigos están en `EmisionDocumento` y permiten verificar la consulta real sin modificar los PDF originales. Para nuevas emisiones, la plantilla publicada debe incluir el objeto QR. No se regeneran ni sobrescriben documentos históricos en esta fase.

## Pendientes de despliegue

El sistema todavía no cuenta con autenticación y autorización completa para los endpoints administrativos existentes de Documentos/Plantillas. No se debe publicar la API en Internet en ese estado: la validación nueva evita exponer IDs, pero las rutas administrativas previas requieren protección antes del despliegue. También quedan para otra fase el flujo administrativo de cancelación/revocación, el escaneo con cámara, firmas avanzadas, lotes Excel y almacenamiento compartido.
