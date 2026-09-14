# Validación QR y seguridad administrativa (fase local)

Estado: implementación y datos de prueba **solo locales** en `feature/validacion-qr-seguridad`. No publicar esta rama ni datos de `App_Data` hasta la revisión del equipo.

## Flujo de emisión y validación

1. En Development se creó una plantilla separada `Constancia QR - prueba de ciclo`, versión 1, asociada a `Constancia` y a la versión de institución de prueba. Contiene título, `{{NOMBRE}}`, `{{FOLIO}}` y un objeto QR cuyo contenido de diseño es `{{QR}}`. Se publicó únicamente esa versión; el intento de editar su diseño publicado devuelve 409.
2. Al preparar una emisión, la API genera folio, código y token aleatorios únicos. El valor de `{{QR}}` se resuelve con `Documentos:PublicBaseUrl` y la ruta `/Validacion/Documento/{token}`. La sustitución del diseño deja el QR como elemento real, no como texto decorativo.
3. La Web genera el QR gráfico con sus dimensiones propias para evitar recortar módulos; el PDF emitido conserva Carta vertical y el QR escaneable. El PDF, los datos y la emisión se guardan en MySQL y `App_Data`.
4. Abrir el QR consulta `/Validacion/Documento/{token}`. El servidor Web consulta la API pública y solo muestra folio, tipo, institución, emisión, vigencia y estado. La consulta manual desde `/Validacion` envía el código en un formulario POST con antifalsificación, sin colocarlo en la barra de direcciones.
5. Cada intento válido o inválido se audita en `Validacion` con UTC, resultado, método, referencia a documento si existe, IP, User-Agent cuando llega e identificador SHA-256 con prefijo de método. No se guarda el token/código completo en esa tabla.

Los PDF históricos previos sin QR se conservaron. El documento de prueba final es el folio `CONSTANCIA-2026-000005` (Carlos Hernández); un primer PDF de prueba con QR recortado se retiró de las tablas locales tras respaldo, y su PDF quedó archivado fuera del repositorio. Por ello hay un salto de folio de prueba; no indica pérdida de una emisión histórica.

## Superficie pública y administrativa

| Ruta | Acceso |
| --- | --- |
| `GET /api/validacion/documentos/{token}` | Anónimo, lectura, límite por IP |
| `GET /api/validacion/codigos/{codigo}` | Anónimo, lectura, límite por IP |
| `POST /api/auth/login` | Anónimo, límite de intentos; emite cookie Identity |
| `GET /api/auth/me`, `POST /api/auth/logout` | Sesión Identity |
| `GET /api/plantillas/**`, `GET /api/catalogos/**` | `CanViewTemplates` |
| `POST /api/plantillas`, `POST .../versiones`, `PUT .../diseno`, `PUT .../variables`, `POST .../publicar` | `CanManageTemplates` |
| `GET /api/documentos/**` (incluido `/pdf` por ID) | `CanViewDocuments` |
| `POST /api/documentos/preparar`, `POST /api/documentos/generar` | `CanIssueDocuments` |
| `GET /openapi/v1.json` en Development y ejemplo WeatherForecast | `AdminOnly` |

No hay descarga pública de PDF por ID, edición pública, búsqueda pública por folio ni lectura pública de entidades EF. La Web `/Validacion` y `/Validacion/Documento/{token}` son anónimas; Dashboard y las pantallas administrativas exigen sesión y rol. `Usuarios` y `Configuracion` continúan siendo pantallas simuladas, restringidas al administrador.

| Rol | Plantillas leer | Plantillas gestionar/publicar | Documentos leer/PDF | Emitir | Usuarios/Configuración |
| --- | --- | --- | --- | --- | --- |
| Administrador | Sí | Sí | Sí | Sí | Sí |
| Diseñador | Sí | Sí | No | No | No |
| Emisor | Sí (para elegir publicada) | No | Sí | Sí | No |
| Consulta | Sí | No | Sí | No | No |

Las acciones de escritura de plantillas/documentos y cierre de sesión API exigen el encabezado `X-SistemaDocs-Request: 1`, además de la cookie Identity. La Web lo envía en sus peticiones y CORS solo permite los orígenes configurados. Esto evita la escritura mediante formularios de sitios externos; no reemplaza Identity ni la autorización por rol.

## Usuarios locales de Development

Se reutiliza `ApplicationUser`, `ApplicationDbContext` y las tablas `AspNet*`. No hubo migración nueva de Identity. El inicializador solo corre en `Development`, crea los cuatro roles si faltan y lee cuentas desde User Secrets con esta estructura (valores ficticios, sin contraseñas aquí):

```text
DevelopmentUsers:Admin:Email
DevelopmentUsers:Admin:Password
DevelopmentUsers:Admin:Role = Administrador
DevelopmentUsers:Disenador:Email / Password / Role = Diseñador
DevelopmentUsers:Emisor:Email / Password / Role = Emisor
DevelopmentUsers:Consulta:Email / Password / Role = Consulta
```

Las contraseñas se generaron localmente y no se imprimieron ni guardaron en Git. En un equipo nuevo hay que configurar sus propios User Secrets y aplicar un proceso explícito de aprovisionamiento para producción. El modo anterior de usuario de integración quedó desactivado en Development.

## Comprobaciones realizadas localmente

- `dotnet build SistemaDocumentos.slnx --no-restore`: cero errores y cero advertencias en API, Web y comprobador de estados. `node --check` pasó en ambos clientes JavaScript.
- MySQL en `127.0.0.1:3306`, base `sistema_documentos`; migraciones existentes al día. No se creó migración nueva en esta fase.
- API y Web iniciaron; la pantalla de acceso apareció al entrar anónimamente a Documentos. Login Web, sesión compartida con API y logout se verificaron.
- PDF de Carlos: una página Carta vertical; QR visible y no recortado. Dos decodificadores independientes extrajeron la URL exacta construida con el token de `EmisionDocumento`. La página pública mostró «Documento válido» y los datos mínimos.
- La consulta API devolvió `Valido` para token y código correctos, y `NoEncontrado` para valores inexistentes. La tabla `Validacion` aumentó en seis filas tras cuatro consultas API y dos Web; hashes de 64 caracteres, referencia al documento válido y ninguna referencia para valores inexistentes.
- Los estados `Vigente`, `Vencido` (por fecha o estado), `Cancelado`, `Revocado` y `NoEncontrado` se comprueban con una función pura en `tests/ValidacionEstados`, sin modificar documentos reales: `dotnet run --project tests/ValidacionEstados`.
- Tras reiniciar ambos proyectos, Dashboard, Documentos, Usuarios, Validación QR, Configuración y Plantillas respondieron 200 con administrador. Anónimo recibió 401 en emisión, edición de plantilla y PDF por ID; diseñador pudo gestionar plantillas pero recibió 403 al emitir; emisor pudo emitir pero recibió 403 al gestionar plantillas; consulta pudo leer pero recibió 403 al escribir; administrador pasó ambas políticas. Una escritura autenticada sin encabezado de protección recibió 403; con encabezado llegó al recurso esperado. Las solicitudes autorizadas de prueba tenían cuerpo inválido o ID inexistente para no crear datos.
- Con diseñador, leer el diseño de la versión publicada devolvió 200 y volver a enviar ese mismo diseño a edición devolvió 409 (inmutabilidad); con emisor, la edición devolvió 403, y sin sesión devolvió 401. La solicitud CORS previa para `PUT` desde `http://localhost:5161` permitió `content-type` y `x-sistemadocs-request`.
- Tras el reinicio, QR y código manual volvieron a mostrar «Documento válido» sin sesión. La Web reenvió el User-Agent a la auditoría; las dos filas más recientes guardaron `QRLocalCheck/1.0`, IP y hash de 64 caracteres.

## Riesgos y trabajo posterior

- La institución de prueba se llama «Institución por configurar». Antes de usar constancias reales debe existir la versión institucional verificada y una política explícita sobre datos públicos.
- La Web y la API comparten cookie de Identity mediante Data Protection del mismo perfil de Windows y host `localhost`. Para desplegar en hosts distintos se necesitan dominio de cookie, almacén de claves compartido, HTTPS obligatorio, proxy confiable, rotación de claves y revisión de revocación de sesiones.
- La consulta de la API ve la IP de la Web cuando actúa como proxy. En producción configurar `ForwardedHeaders` únicamente desde proxies de confianza para auditar la IP del visitante. El User-Agent sí se reenvía desde la Web.
- La validación pública usa token/código no secuencial, pero el token aparece por diseño en la URL QR; restringir logs, analítica y enlaces externos para minimizar filtraciones. El servidor no imprime rutas de token en logs de nivel Information.
- Las cuentas de prueba y el nombre institucional de prueba no deben pasar a producción. No se implementaron cancelación completa, firmas avanzadas, lotes Excel, correo, nube ni despliegue.
- Los respaldos SQL y ZIP, el PDF de prueba y las capturas están fuera del repositorio. `App_Data` sigue ignorada por Git.
