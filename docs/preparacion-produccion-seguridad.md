# Preparación para producción, seguridad y operación

**Actualización posterior — render server-side, 29/09/2026:** esta auditoría conserva la evidencia histórica de la preparación. Sus dos commits fueron publicados con autorización hasta `64e5f6a`. En la fase local posterior se eliminó PDF cliente del contrato oficial: ahora Chromium/Fabric genera desde información canónica. Ver [renderizado-pdf-servidor.md](renderizado-pdf-servidor.md) para arquitectura, Playwright .NET 1.63.0 (MIT, distinto de licencia del driver), pruebas, instalación, fuentes y límites. No se publicó esta nueva fase ni se desplegó. Las secciones «riesgo PDF» y «decisión de renderer» siguientes describen el estado anterior, no el contrato vigente.

## Auditoría inicial (29 de septiembre de 2026, antes de modificar código)

Inicio verificado: develop limpio, HEAD y origin/develop en `4db55c848c76a015764fff959ce9796ed66bbb2e`; main local `a718a1e9e5038d12620ea60b60c70de33a3f8fe3`. Esta fase es exclusivamente local, sin despliegue, push ni ramas nuevas.

| Área | Estado encontrado | Trabajo necesario |
|---|---|---|
| Frameworks | API net10.0, Web net8.0; Identity/EF/Pomelo 9 | Conservar frameworks; registrar plan de soporte |
| Configuración | localhost y connection string root sin password en appsettings base; secretos reales en User Secrets | Quitar fallback del archivo base y validar configuración Production |
| URLs | PublicBaseUrl predeterminada localhost; API URL repetida en controladores | Development explícito; Production obligatoria/HTTPS |
| Cookies | Compartidas, HttpOnly/Lax/SameAsRequest; stamp/activo por petición | Always Secure y caducidad explícita en Production |
| Data Protection | ApplicationName compartido; almacenamiento predeterminado del perfil | Directorio externo obligatorio/persistente y protección en reposo configurable |
| Proxy | Sin forwarded headers explícitos | Allowlist de IPs/redes, límite de saltos; nunca confiar globalmente |
| CORS/CSRF | Allowlist localhost con credenciales; cabecera custom API; antiforgery MVC | Validar orígenes Production; conservar ambas estrategias |
| Errores/logs | ProblemDetails API, página Web; sin correlación uniforme; log de excepción puede incluir paths | Correlación, logs JSON seguros y errores sin rutas/tokens |
| Health/configuración | Sin live/ready; Configuración es maqueta | Health simple, diagnóstico Admin sin secretos ni edición de appsettings |
| Storage | Raíces duplicadas; firmas/logos fijados a App_Data; no servido como contenido estático | Raíz única configurable; controles de contención y permisos |
| Upload | PDF 25 MB, diseño 15 MB, firmas/logo 2 MB, Excel 5 MB/100 filas; JSON base64 puede exceder request predeterminado | Opciones y techos coherentes; no uploads ilimitados |
| PDF | Cliente Fabric 7.4/jsPDF rasteriza; API solo cabecera, tamaño, Base64 y SHA; transacción vincula preparación/actor/publicación/firma | Validar sobre y estructura del formato emitido; documentar que no verifica correspondencia visual |
| Preparación | Individual en memoria, consumo único; lotes/reemisión con idempotencia persistente | Expiración en núcleo compartido; documentar reinicio/instancia única |
| Dependencias | Auditoría NuGet directa/transitiva: ninguna vulnerabilidad reportada por fuentes actuales; existen versiones superiores | No majors indiscriminadas ni PDF engine nuevo por experimento |
| Debug | WeatherForecast protegido Admin; OpenAPI solo Development/Admin | Retirar ejemplo WeatherForecast de superficie Production |
| Permisos | Administración por policies; QR/código públicos; documentos/PDF no anónimos | Inventario y regresión, sin ampliar roles |

No hay migración automática al arrancar; Development únicamente crea roles/cuentas configuradas en User Secrets. No existe un bootstrap Production diseñado. QA no se elimina; se distingue por correos `.test`, nombres QA y manifiestos externos.

### Riesgo PDF detectado

Un Emisor autorizado puede sustituir los bytes antes de confirmar. SHA-256 certifica los bytes guardados, **no** que representan fielmente datos, firma, QR o plantilla publicados. La BD y la preparación son autoridad de datos; la UI no es una frontera de seguridad. El hardening de esta fase no podrá prometer integridad semántica ni firma criptográfica. Se documentará una alternativa server-side compatible con Fabric sin incorporarla todavía.

## Implementación local

Esta fase prepara la operación y endurece controles; no constituye un despliegue ni una certificación de seguridad del documento. Sigue en develop y no incluye migraciones nuevas.

### Configuración y Options

API y Web compilan las fuentes compartidas de `shared/Hosting`. `SecurityOptions`, `ProxyOptions`, `KeyRingOptions`, `TrafficOptions`, `UploadOptions` y `ApiEndpointOptions` separan responsabilidades. API conserva `DocumentosOptions` y `PlantillasOptions` y añade `StorageOptions`. Los valores críticos se validan antes de aceptar solicitudes. Web consume ApiEndpointOptions en clientes y controladores, sin fallback localhost en código. La configuración se trata como configuración de arranque; cambiar infraestructura requiere reiniciar ambos procesos.

Los archivos base no contienen conexión de MySQL ni URLs locales de respaldo. Development define las URLs HTTP/HTTPS locales, los hosts y `Storage:RootPath = App_Data/recursos`. La conexión y cuentas locales continúan en User Secrets. Production contiene campos vacíos deliberados: un operador debe completarlos mediante configuración externa. No crea carpetas de almacenamiento o claves silenciosamente en Production.

| Clave / variable estándar | Aplicación | Regla |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | API | Requerida, con servidor/base/usuario; password obligatorio fuera de Development. Nunca versionar el valor |
| `Documentos__PublicBaseUrl` | API | Origen absoluto HTTP/HTTPS en Development; HTTPS fuera de Development; sin credenciales, query, fragmento o path adicional |
| `Api__BaseUrl` | Web | Mismas reglas de origen; obligatorio. Las llamadas reales validan normalmente el certificado TLS |
| `AllowedHosts` | Ambas | Lista explícita separada por `;`, sin comodines en Production |
| `Cors__AllowedOrigins__0`, `__1`, etc. | API | Lista explícita; HTTPS en Production, sin slash final ni comodines |
| `Storage__RootPath` | API | Production: directorio absoluto, existente, externo al repo/contenido web, sin junctions y escribible |
| `DataProtection__KeysPath` | Ambas | Production: carpeta externa existente, compartida por ambas aplicaciones, nunca repo/wwwroot |
| `DataProtection__ProtectionMode` | Ambas | `Dpapi` en Windows o `Certificate` con thumbprint configurado; requiere permisos de lectura/escritura |
| `DataProtection__CertificateThumbprint` | Ambas | Identificador no secreto; clave privada/certificado y permiso de uso suministrados por el operador |
| `Proxy__KnownProxies__0`, `Proxy__KnownNetworks__0` | Ambas | IPs o CIDR del proxy real; vacíos = no confiar en forwarded headers; no red /0 |
| `Proxy__ForwardLimit` | Ambas | 1 por defecto, de 1 a 5; configurar según saltos conocidos |
| `Security__CookieHours`, `Security__SlidingExpiration` | Ambas | 8 horas/true por defecto; rango 1–24 |
| `Traffic__LoginPerMinute` | Ambas | Web Production 10, API 100 (presupuesto del proxy); Development 100. Ajustar con métricas |
| `Traffic__ValidationPerMinute`, `Traffic__ApiValidationPerMinute` | Web / API | 30 por visitante Web y 300 por IP API; límite API configurable para tráfico agregado del proxy |
| `Traffic__HealthPerMinute` | Ambas | 60 por IP por defecto |
| `Uploads__RequestBytes`, `Uploads__MultipartBytes` | Ambas | 36 MiB / 6 MiB por defecto; techos 40/6 MiB; los límites funcionales siguen siendo menores |

localhost no se usa implícitamente fuera de Development. Una URL HTTPS localhost explícita se admite para pruebas TLS locales; no representa una dirección pública y no funciona desde otro dispositivo. La instalación real deberá proporcionar su dominio HTTPS. Usar preferiblemente un único hostname para Web y API detrás del proxy, con las rutas API encaminadas al backend: la cookie actual es host-only y Lax; configurar subdominios distintos exige revisar arquitectura de cookies y CSRF antes de desplegar.

### HTTPS, cookies y claves

Production redirige HTTP a HTTPS y añade HSTS de 180 días; no activa includeSubDomains de forma indiscriminada. ASP.NET excluye localhost de HSTS por defecto; se verificó HSTS con un host de despliegue simulado. El proxy debe terminar TLS con certificado válido y comunicar el esquema únicamente desde una IP/red permitida. No se instaló certificado nuevo ni se configuró dominio.

API/Web comparten `.SistemaDocumentos.Auth`, scheme de Identity y ApplicationName `SistemaDocumentos`. HttpOnly y SameSite=Lax; Secure=Always fuera de Development. Caducidad explícita de ticket, sliding configurable, cookie de sesión (sin "recordarme" nuevo). Antiforgery también usa cookie segura. Identity conserva mínimo 12 caracteres, complejidad, lockout de 5 fallos/15 minutos, validación de stamp/activo y cambio obligatorio. Perder la API invalida la comprobación Web y da 503 en acceso privado.

Las claves de Production persisten y se protegen en reposo. Dpapi requiere misma cuenta Windows para las dos aplicaciones y recuperación del contexto criptográfico del usuario; copiar XML no basta para restaurar en otra máquina/cuenta. Para ese escenario usar un certificado compartido autorizado, con respaldo seguro de clave privada y password externo. Restringir acceso a la identidad de ejecución y operadores de respaldo. La configuración explícita de un directorio sustituye la estrategia predeterminada: hay que configurar también el cifrado. [Documentación de Data Protection](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-10.0).

### Proxy, CORS, CSRF y cabeceras

Forwarded headers se procesan al inicio: únicamente X-Forwarded-For/Proto de proxies/redes conocidos y con límite de saltos. Se eliminan los valores predeterminados de confianza; no se admite `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` como alternativa global. El proxy debe limpiar/sobrescribir headers entrantes y Kestrel debe quedar inaccesible desde Internet. IIS/Nginx deben probarse con su topología real. [Guía oficial de proxy](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0).

CORS solo concede credenciales a orígenes explícitos. MVC conserva antiforgery en escrituras, incluidos login/logout/cambio de contraseña. API conserva encabezado custom `X-SistemaDocs-Request: 1` en escrituras administrativas y CORS; login API no utiliza antiforgery MVC. Autenticación por defecto requerida mediante fallback policy; las excepciones públicas se marcan expresamente.

Respuestas: nosniff, no-referrer, DENY/frame-ancestors none, Permissions-Policy sin cámara/micrófono/geolocalización. API CSP default-src none. Web usa CSP compatible parcial: base-uri self, object-src none, frame-ancestors none, form-action self. No se afirma cierre completo de CSP/XSS: faltan externalizar scripts/estilos inline, fuentes/CDN y aplicar nonces/hashes o assets locales con una regresión dedicada. La zona QR de consulta actual no usa cámara. Una futura función de escaneo deberá revisar Permissions-Policy.

Páginas privadas, login, consultas públicas, PDF y ZIP reciben `Cache-Control: no-store, private`. Assets estáticos propios `/lib`, `/css`, `/js` mantienen comportamiento estático. Firmas y logos se leen mediante endpoints autorizados, no static files. MIME de PDF/ZIP fijo, Content-Disposition construido por servidor; nombres sanitizados incluyendo caracteres de control y reglas multiplataforma.

### Errores, correlación y logs

X-Correlation-ID entrante solo admite 8–64 letras/números/guiones; en caso contrario se genera GUID. La Web lo transmite al HttpClient interno. API devuelve ProblemDetails sin SQL, rutas, token en Instance o stack trace, con correlationId. Los códigos HTTP sin cuerpo también se normalizan. Web usa página de error segura y referencia de correlación, incluso en Development. No se imprime el objeto Exception en logs de errores controlados.

Production emite JSON UTC con propiedades de método, controlador, status, duración y correlación para solicitudes críticas/fallidas. No registra request path, query, cuerpos o headers. Los scopes HTTP del framework contienen RequestPath y podían incluir tokens: se deshabilitó su exportación al JSON y se añade correlación explícita. Se suprimen logs automáticos de HTTP/EF que podrían incluir URL/SQL; readiness y handlers emiten señales sanitizadas. La auditoría administrativa de negocio permanece en Bitacora. Falta definir destino, rotación/retención, alertas y acceso de operadores en el despliegue concreto.

### Health y configuración administrativa

`/health/live` en API/Web informa que el proceso está vivo. `/health/ready` en API comprueba conexión a MySQL, migraciones, lectura/escritura controlada de storage y directorio de claves explícito. La prueba de archivo usa nombre aleatorio y DeleteOnClose; no crea documentos. API externa solo devuelve Healthy/Unhealthy (200/503). Readiness tiene timeout controlado y logs sin detalles de conexión.

`GET /api/configuracion/diagnostico`, `/Configuracion` y `/Configuracion/Diagnostico` requieren Administrador. Muestran entorno, versión informativa de assembly/build, estados, migraciones, URL pública y límites; no contraseña, conexión, ruta completa de storage/claves o token. No ejecutan Git ni escriben appsettings, ni aplican migraciones. En Development la etiqueta de Data Protection distingue la estrategia del perfil de la persistencia externa explícita.

### Almacenamiento y archivos

DocumentoStorage, DisenoStorage, FirmaStorage e InstitucionLogoStorage usan una sola raíz `Storage:RootPath`. No se cambió el App_Data existente de Development. Resolución central rechaza rutas absolutas, `..`, `.` y segmentos vacíos, backslashes, ADS `:`, enlaces y escapes fuera de raíz; respeta sensibilidad de paths Linux. El cliente trabaja con IDs y no envía rutas de disco para descargar archivos. La identidad de API solo necesita leer/escribir/crear/borrar sus temporales; no permisos de administrador. La Web no necesita escribir recursos API. No se cambiaron ACL de instalación: el ensayo de permisos se limitó a una carpeta QA nueva y retiró el deny al terminar.

| Archivo | Límite / validación |
|---|---|
| Excel | .xlsx, 5 MiB, 100 filas/50 columnas; controles ZIP/uncompressed; sin .xls/cálculo de fórmulas |
| Firmas/sellos | 2 MiB por imagen PNG/JPG; extensión/MIME, firma binaria, dimensiones/píxeles, PNG CRC/JPEG estructural y SHA |
| Logo | PNG 2 MiB; reutiliza validación de FirmaStorage; integridad al leer |
| Imagen incrustada de editor | 5 MiB por imagen, JSON total 15 MiB; PNG/JPG/WebP/GIF (QR), Base64/MIME/magic; sin SVG ni URLs externas en nuevos guardados |
| PDF confirmado | 25 MiB máximo, configurable a menor tamaño para nuevas emisiones; request global compatible con Base64; comprobación antes de asignar bytes |
| ZIP descargado | Total PDF hasta 100 MiB; agrupación en memoria; dueño del lote y autorización |

Las imágenes incrustadas se comprueban superficialmente; no se incorporó antivirus/parser de imagen completo. No se reescriben diseños históricos al leer. Los PDF ya guardados se verifican contra longitud y SHA de Recurso antes de descargar; reducir límite de nuevas emisiones no reduce el techo histórico de lectura de 25 MiB.

Excel y ZIP usan memoria limitada; importaciones expiran/se limpian y se requieren permisos por usuario. PDF usa `.pending` con nombres GUID, promoción tras validaciones y limpieza en rollback/cancelación. Un worker retira únicamente temporales propios `.pdf.tmp` con más de 24 h, nunca recursos finales ni JSON. Un apagado abrupto entre mover archivo y confirmar transacción puede dejar un archivo final huérfano; reconciliarlo exige procedimiento posterior respaldado, no borrado automático en esta fase.

### Permisos e IDOR

| Superficie | Acceso efectivo |
|---|---|
| API login, validación por token/código, health | Anónimo; rate limiting. Login es la única escritura de acceso anónima, además de auditoría interna de validaciones |
| Web login/denegado/error, Validacion, health/live | Excepciones explícitas públicas; antiforgery en POST MVC |
| auth/me/logout/cambiar-password | Autenticado; control de estado/stamp/cambio requerido |
| Usuarios, Auditoria, Instituciones, TiposDocumento, Configuracion | Administrador |
| Firmantes/imagen/historial y mantenimiento | Administrador; opciones de selección Admin/Diseñador/Emisor |
| Plantillas/catálogos del editor | Lectura por roles de visualización; creación/edición/publicación Admin/Diseñador |
| Documentos/datos/PDF/firmas históricas | Admin/Emisor/Consulta; generación/reemisión Admin/Emisor; cambios de estado Admin |
| Lotes/ZIP/importación | Admin/Emisor y control de dueño; cambiar GUID no elude propiedad (404) |
| OpenAPI | Solo Development y Administrador |
| WeatherForecast | Ejemplo conservado solo Development/Admin; 404 en Production para Admin |

La lectura documental es institucional por rol, no por usuario creador; no se introdujo una regla de propiedad distinta de negocio. No existe aislamiento multi-tenant por institución. Si se requiere privacidad por institución/beneficiario, hay que definirla y aplicarla antes del despliegue. Los IDs secuenciales de documentos no son autorización: siempre requieren policy. QR usa token aleatorio, DTO público reducido (estado, folio, institución, tipo y fechas), sin beneficiario/IDs/rutas/hashes/usuarios ni contenido de archivos. Un token parecido no produce sugerencias.

### MySQL, migraciones, UTC y bootstrap

No hay migración automática en Production ni botón para aplicarla. Provider declara MySQL 8 explícitamente, evitando AutoDetect que abría conexión durante construcción; instalación debe usar versión de MySQL compatible con Pomelo/EF actual. Esquema atrasado = readiness 503 y advertencia en diagnóstico. Restaurar herramientas locales con `dotnet tool restore`, revisar `dotnet ef migrations script --idempotent`, respaldar, aplicar mediante proceso del operador y volver a comprobar readiness. El manifiesto local fija dotnet-ef 9.0.20; no se alteró la herramienta global. No generar migración vacía.

Auditoría, emisión, expiración y últimos accesos usan UTC. Usuarios/Auditoria lo indican explícitamente; las vistas documentales mantienen presentación existente de fechas de documento. No se introdujo conversión silenciosa a zona local ni requerimiento de zona del servidor. Futuro formato regional debe mantener fecha civil de vigencia separada del instante UTC.

Production no crea usuarios con password fijo ni lee DevelopmentUsers. Propuesta de primer Admin: comando de inicialización fuera del host web, ejecutado por operador tras migrar, con email/password desde secret provider; crear roles estructurales, cuenta con cambio obligatorio, auditar, rechazar si ya hay Admin activo y retirar secretos bootstrap después. No se implementó endpoint/setup anónimo o comando incompleto. En una instalación nueva ese bootstrap debe implementarse/probarse antes de habilitar acceso de operadores. Los seeds técnicos históricos inactivos no son cuentas de acceso institucional.

### Backup y restauración

Estado coherente = MySQL + recursos de Storage + claves Data Protection + contexto/certificado que permite descifrarlas. Mantener ventana sin escrituras/worker, identificar build/esquema/fecha UTC, exportar SQL con single-transaction/routines/triggers, copiar toda la raíz (incluye JSON de plantillas, PDF, logos, firmas/sellos), copiar claves y guardar hashes/manifest fuera del repo. Cifrar el respaldo y restringir permisos: SQL contiene hashes de Identity y datos documentales; XML protegido sigue siendo material sensible. Nunca publicar backup ni password en comandos/logs.

Restaurar primero en una BD y carpeta aisladas; restaurar esquema+datos, recursos y claves/contexto, configurar rutas/conexión externas, comprobar migraciones y hashes, login, documentos/PDF, firmas, QR y auditoría. Mantener acceso aislado mientras se verifica; no usar el editor para sobrescribir diseños históricos. Reabrir tráfico solo con comprobación completa. Cambiar dominio no reescribe los QR históricos: conservar su URL pública o planear un redireccionamiento permanente.

Ensayo local: respaldo previo con API/Web detenidas, 37 documentos, 162 datos, 37 emisiones, 26 firmas documentales, 63 recursos, 9 usuarios, 397 Bitacora y 379 Validacion. Restaurados en `sistema_documentos_restore_20260929165212` y carpeta externa; comparación SHA de 63 recursos correcta. API Production contra copia restaurada confirmó Identity, usuarios, firmantes, auditoría, PDF y QR. Las claves respaldadas se usaron en ambas aplicaciones para login compartido. Los backups y las dos copias de ensayo (incluida una primera comparación interrumpida por CRLF en script) se conservan fuera del repo; no se borró nada de la base activa.

### Flujo PDF y decisión de renderer

Fabric 7.4.0 + jsPDF rasteriza el diseño resuelto en navegador; el cliente transmite Base64. Servidor vincula bytes a preparación de actor autorizado, folio/variables/token propios, publicación/versiones/catálogos vigentes y firmantes revalidados, dentro de transacción. Individual consume una preparación una vez y ahora no permite que otro actor la consuma; lotes/reemisiones conservan idempotencia persistente y replay del resultado confirmado. Expiración se comprueba también en núcleo común. Reiniciar pierde preparaciones individuales no confirmadas; lotes/reemisiones son recuperables según sus reglas.

Hardening añadido: tipo application/pdf para data URI (Base64 puro se interpreta como PDF), cabecera, tamaño antes/después de decodificar, cierre EOF/startxref y referencias mínimas del sobre clásico jsPDF, página simple/dimensiones contra publicación y rechazo de ciertos marcadores activos explícitos. No es parser PDF general: no detecta toda ofuscación, malware, streams adulterados o firmas criptográficas. Fallos esperados se rechazan antes de crear recurso/documento/firma. SHA del archivo se calcula en servidor y se vincula mediante Recurso/Emision; se vuelve a verificar al descargar. jsPDF incluye folio como título y creator SistemaDocumentos informativos, sin token/preparacionId/usuario en metadata.

La prueba cambió un byte del stream de un PDF verdadero y el validador básico lo aceptó sin guardarlo. Esto demuestra una limitación real. Un Emisor también puede renderizar otro contenido con dimensiones correctas: ni la cabecera, metadata ni SHA prueban que el PDF representa la plantilla, datos, QR o firma. No declarar integridad documental semántica ni firma electrónica avanzada.

| Alternativa | Fidelidad y funciones | Operación / coste | Decisión |
|---|---|---|---|
| A. Cliente + checks | Conserva exactamente canvas, imágenes, firmas visuales, QR y tablas actuales; fuentes dependen del navegador | Sin motor extra; CPU del cliente y pestaña abierta; bytes manipulables | Adecuada para continuar pruebas locales, insuficiente como garantía del PDF institucional |
| B. Worker Chromium/Fabric server-side | Reutiliza snapshot y renderizador, alta fidelidad probable; fonts/assets controlados y QR/firma resueltos por servidor | Windows/Linux; sandbox, bloqueo de red/URLs, browser pool con concurrencia/timeout/memoria; dependencias Chromium/fonts. Rendimiento debe medirse | Recomendación para siguiente fase de integridad, conserva editor y sustituye aceptación del PDF cliente |
| C. Motor dedicado (ej. QuestPDF) | Texto/vector/tablas estructuradas excelentes; habría que traducir JSON Fabric, rotaciones/grupos/fonts y probar diferencias | Windows/Linux según soportes nativos; nueva DSL y mantenimiento; licencia debe validarse para institución final; benchmark pendiente | Considerarlo para documentos nuevos estructurados, no introducirlo ahora para replicar editor |

Recomendación B es una decisión técnica de proyecto, no un benchmark realizado: worker recibe una preparación inmutable del servidor, carga únicamente assets aprobados, genera bytes en servidor, calcula SHA y confirma en núcleo existente; rechaza PDF arbitrario de cliente. Mantener aislamiento, límites y tests dorados de plantilla/texto/QR/firmas/tamaño. Si se requiere autenticidad criptográfica después, diseñar firma documental separadamente.

Playwright usa Apache-2.0; versión de producción no seleccionada ni dependencia añadida al producto (se usa solo el runtime QA existente). Chromium/fuentes tienen avisos propios que deben incluirse. [Licencia oficial Playwright](https://github.com/microsoft/playwright/blob/main/LICENSE). QuestPDF se evaluó sin instalar paquete ni elegir versión binaria: la guía/licencia 3.0, vigente desde 6 julio 2026, exige comprobar elegibilidad; la licencia Community no es simplemente MIT/OSI, y sector público no académico no es elegible gratuitamente. No se asumió elegibilidad de esta institución. [Guía vigente](https://www.questpdf.com/license/guide.html), [términos oficiales](https://github.com/QuestPDF/QuestPDF/blob/main/LICENSE.md?plain=1).

### Dependencias y soporte

Auditoría NuGet directa/transitiva no reportó vulnerabilidades en fuentes consultadas. Se actualizaron parches de Identity/EF Design/Tools 9.0.0 → 9.0.20 y OpenAPI 10.0.10 → 10.0.12; Pomelo 9.0.0, ClosedXML 0.105.1 y Microsoft.OpenApi 2.12.2 se conservaron. Compilación y modelo EF se revalidaron. Esto no es un análisis de vulnerabilidades de todos los runtimes, assets JS o SO.

API sigue net10.0 y Web net8.0 (estado histórico, no necesidad de negocio demostrada); no se migró framework. La máquina tiene runtimes ASP.NET 8.0.29/10.0.10; antes de instalar producción deben actualizarse a los parches soportados del momento (8.0.31/10.0.12 en la revisión). .NET/EF 9 y .NET 8 terminan soporte el 10 noviembre 2026; .NET 10 el 14 noviembre 2028. Planear Web a .NET 10 y EF/Pomelo compatibles conjuntamente antes del límite, en fase autorizada. [Política Microsoft, revisión septiembre 2026](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core).

### Resultados y límites de las pruebas

Evidencias externas: `C:\Users\Jorge\Documents\SistemaDocumentos\Verificaciones\2026-09-29-produccion`. No se versionan resultados, capturas, SQL, claves, Excel, JSON QA o PDF. Scripts nuevos sanitizan errores sin imprimir call logs/headers. Los scripts antiguos de auditoría QA se corrigieron para filtrar acciones en servidor: suponer que UsuarioCreado seguía en la primera página de 100 eventos fallaba al crecer el historial.

- Production simulada: 45 controles de arranque inválido (conexión/URL/CORS/hosts/storage/claves/proxy), ACL no escribible en carpeta QA, restore real, cookies, migraciones, PDF/QR, CORS permitido/denegado, readiness storage/claves/DB, logs sanitizados, 429 y expiración sin registros parciales.
- TLS real local: 22 controles API/Web HTTPS, login/logout/cookie compartida, editor/CORS, diagnóstico, PDF privado, QR anónimo, límites de login/validación Web; certificado Development existente, sin instalar ni desactivar validación TLS. Node QA requiere `--use-system-ca` para usar la confianza Windows existente.
- Operación Development: 109 controles iniciales y 107 en repetición sin emisión nueva, incluyendo cinco PDF inválidos (no PDF, MIME falso, vacío, excesivo, truncado), correlación, roles 401/403, CSRF, cache/descarga, actor ajeno y ausencia de filas parciales.
- Unidad Produccion: 32 controles de sobre PDF/alteración, URI, paths, actor/consumo y fuentes de imagen; alteración aceptada como limitación explícita. Estados/folios/Excel previos: 56 controles aislados.
- Regresión completa: cuentas/Identity/auditoría 183 controles, ciclo de vida 64, lotes/roles/propiedad 56, catálogos/persistencia/UI 57; editor completo y recuperación de reemisión tras reinicio + preview Excel sin emitir. Usuarios/documento QA sobreviven a reinicio; no errores JS en resultados aprobados.
- Única emisión nueva: ID 171, `CQAN-2026-000020`; PDF revisado visualmente (texto/folio/firma/sello/QR), QR decodificado legible, código/URL validados. 38 documentos al final; los 63 recursos previos permanecen byte por byte iguales. No pruebas de volumen ni limpieza de QA.
- MySQL indisponible se probó mediante puerto aislado no accesible: live 200, ready 503, error API seguro con correlación. Intento literal de detener MySQL80 fue denegado por Windows (ServiceCommandException); no se afirma que el servicio se detuvo. Se comprobó que continuó Running y readiness se recuperó. Falta repetir stop/start real con permisos del operador en una ventana controlada.
- Solución: 0 errores/0 advertencias en compilación con procesos de prueba detenidos; modelo EF sin diferencias, nueve migraciones aplicadas. Un intento durante un servidor de pruebas activo encontró el bloqueo de DLL de Windows; se cerró el proceso y se recompiló limpiamente.
- Auditoría del repositorio: comparación con secretos Development/MySQL y tokens QR reales, sin valores encontrados; App_Data ignorada. `.gitignore` añade defensa para claves/certificados privados/backups/copias QA accidentales.

Persisten como prerrequisitos de una instalación real: infraestructura HTTPS/proxy y permisos reales, parches/plan de soporte, bootstrap Admin, destino/retención de logs/backups, prueba de certificado y recuperación entre máquinas si se usa, CSP completa y renderer server-side. No se implementó despliegue, Docker/cloud/CI, móvil/MFA/SSO/email/e.firma. Ver `despliegue-checklist.md` antes de autorizar instalación. Los commits de esta fase son locales; no publicar sin nueva autorización.
