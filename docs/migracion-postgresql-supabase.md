# Preparación de SistemaDocs para PostgreSQL y Supabase

Rama `feature/supabase-migration`, basada en el `develop` de GitHub en `a635e36271081acb2532896bcd6697d5c802e5dc`. El entorno de prueba usa datos ficticios y sólo escucha en la máquina local. La identidad del proveedor, el proyecto de destino, el servidor de aplicaciones y el dominio siguen por confirmar.

## Inventario y decisiones

| Componente | Hallazgo y preparación |
| --- | --- |
| API y datos | ASP.NET Core .NET 10 con EF Core 9, Pomelo y MySqlConnector. `ApplicationDbContext` conserva las 13 migraciones de MySQL. El proveedor opcional Npgsql usa `PostgreSqlDbContext`, el mismo modelo funcional y su propia migración inicial en el esquema `sistemadocs`. El historial MySQL pertenece al origen. |
| Modelo | El esquema inicial incluye Identity, instituciones y catálogos versionados, plantillas, recursos, firmas, documentos, folios, auditoría, QR, relaciones, operaciones persistidas y lotes. Convierte tipos MySQL como `longtext`, `datetime(6)` y los GUID almacenados como caracteres. La migración agrega los datos estructurales de una instalación vacía, incluida la primera versión del tipo Constancia. El modelo de MySQL se conserva como predeterminado. |
| Concurrencia | Los folios en PostgreSQL usan un incremento atómico por tipo y año mediante `ON CONFLICT … RETURNING`. Se adaptaron los bloqueos de cuentas, catálogos, plantillas, firmantes, operaciones y lotes. Se conserva el tratamiento de `NOWAIT` y la selección de trabajo con `SKIP LOCKED`. |
| Autenticación | ASP.NET Core Identity sigue administrando cuentas, hashes, roles, cookies, tokens móviles y permisos de institución. API y web comparten el anillo de claves de Data Protection. El permiso global requiere autorización explícita. La instalación de prueba usó el alta inicial supervisada y deshabilitó las cuentas automáticas de desarrollo. |
| Archivos | `Recurso` registra ruta, tamaño, hash y metadatos. Los bytes de PDFs, diseños, firmas, logos y otros recursos viven en el volumen indicado por `Storage:RootPath`. La primera etapa conserva este almacenamiento y el renderer Chromium/Playwright. |
| Web y Android | La web MVC se comunica con la API y parte del JavaScript llama directamente a su origen configurado. Android Kotlin/Compose también usa la API y configura el origen institucional HTTPS mediante `productionApiUrl`. No hay conexión móvil ni web directa con la base. |
| Herramientas operativas | El instalador de Windows, su aprovisionamiento y los scripts actuales de copia y restauración de base están escritos para MySQL. El despliegue PostgreSQL necesita su propio procedimiento operativo. |

## Reproducción local

Instalar o usar una instancia de PostgreSQL de pruebas en loopback. Crear una base nueva exclusiva con nombre `sd_supabase_qa` y un usuario ficticio. Crear de antemano las carpetas externas y privadas para archivos y claves, fuera del repositorio. Ejemplo para Windows con API y web bajo el mismo usuario, en sesiones PowerShell separadas para cada proceso:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Database__Provider = 'PostgreSql'
$env:ConnectionStrings__DefaultConnection = 'Host=127.0.0.1;Port=55459;Database=sd_supabase_qa;Username=USUARIO_QA;Password=CONTRASENA_QA'
$env:DevelopmentUsers__SeedEnabled = 'false'
$env:Storage__RootPath = 'C:\ruta-externa\sistemadocs-qa\recursos'
$env:DataProtection__KeysPath = 'C:\ruta-externa\sistemadocs-qa\claves'
$env:DataProtection__ProtectionMode = 'Dpapi'
$env:Documentos__PublicBaseUrl = 'http://127.0.0.1:55462'
$env:Cors__AllowedOrigins__0 = 'http://127.0.0.1:55462'
$env:Api__BaseUrl = 'http://127.0.0.1:55461'

dotnet tool restore
dotnet build SistemaDocumentos.slnx
dotnet ef migrations has-pending-model-changes --context PostgreSqlDbContext --project backend/SistemaDocumentos.Api --no-build
dotnet run --project backend/SistemaDocumentos.Api --no-build --no-launch-profile -- --sd-migrate-empty
dotnet run --project backend/SistemaDocumentos.Api --no-build --no-launch-profile -- --sd-check-schema
```

Para un piloto vacío con una institución ficticia, suministrar `SISTEMADOCS_BOOTSTRAP_EMAIL`, `SISTEMADOCS_BOOTSTRAP_PASSWORD` y `SISTEMADOCS_BOOTSTRAP_INSTITUTION` en la sesión del proceso. El siguiente comando requiere una base exclusiva con prefijo `sd_`. Limpiar las tres variables antes de iniciar la API.

```powershell
dotnet run --project backend/SistemaDocumentos.Api --no-build --no-launch-profile -- --sd-bootstrap-installation --confirm-global-access
dotnet run --project backend/SistemaDocumentos.Api --no-build --no-launch-profile -- --urls http://127.0.0.1:55461
dotnet run --project web/SistemaDocumentos.Web --no-build --no-launch-profile -- --urls http://127.0.0.1:55462
```

Ejecutar la última línea en la sesión independiente de la web. `/health/ready` en la API requiere también que Chromium de la versión de Playwright usada por el proyecto esté disponible. Para revisar el DDL antes de aplicarlo, generar el SQL con `dotnet ef migrations script --idempotent --context PostgreSqlDbContext --project backend/SistemaDocumentos.Api`. La fábrica de EF usa una dirección loopback ficticia para generar o comparar el modelo. Para aplicar migraciones se usa la configuración explícita de la API.

## Piloto en el servidor pendiente de confirmar

1. **Servidor y accesos.** Confirmar si el servicio es Supabase y si se dispone de un proyecto piloto dedicado. Confirmar un host capaz de ejecutar de forma persistente API y Web ASP.NET Core .NET 10, Chromium con sandbox y un volumen privado, con permisos para configurar el proxy y TLS. Probar primero desde el host real la salida a PostgreSQL.
2. **PostgreSQL.** En Supabase, usar conexión directa para migraciones y conexiones persistentes si hay conectividad. El *session pooler* es la alternativa IPv4. La aplicación necesita una sesión estable para los bloqueos con nombre. Usar `SSL Mode=VerifyFull` en producción con el nombre y la CA correctos. Guardar la cadena sólo en la configuración privada de la API. Usar un rol de migración para DDL y otro de servicio con `USAGE` del esquema y permisos necesarios en tablas y secuencias. El esquema `sistemadocs` debe quedar fuera de los esquemas expuestos por la Data API y sin privilegios de `anon` o `authenticated`. Verificar los permisos con el rol de servicio antes del piloto. Si el destino usa la base administrada `postgres`, revisar y aplicar el script al esquema dedicado, o usar `--sd-migrate` de forma supervisada y luego `--sd-check-schema`.
3. **Dominio y HTTPS.** Usar un origen HTTPS compartido. En el proxy, dirigir `/api/*` a Kestrel API y las páginas y estáticos a Web. Resolver por separado las rutas de salud para operación. Configurar los valores de `AllowedHosts`, `Proxy:KnownProxies`, `Cors:AllowedOrigins`, `Api:BaseUrl` y `Documentos:PublicBaseUrl` según los nombres y saltos reales. Verificar que Web pueda resolver su origen API desde el host y que la cookie de Identity y los encabezados funcionen desde el navegador. Configurar `productionApiUrl` en Android tras comprobar el DNS y la cadena TLS en un dispositivo.
4. **Persistencia.** Montar archivos y el anillo de claves en rutas privadas y persistentes. Configurar protección del anillo según el anfitrión y probar restauración y descifrado con sus identidades de servicio. El anillo también protege operaciones de emisión pendientes y tokens. Mantener una sola instancia de API en el primer piloto porque parte de las cargas Excel temporales y la coordinación del renderer residen en el proceso. Probar Chromium, fuentes, generación PDF y permisos reales desde la identidad que ejecute la API.
5. **Aceptación.** Repetir login, permisos entre dos instituciones, búsqueda por acentos y mayúsculas, QR, descarga PDF, reemisión, lotes e interrupción/reinicio. Verificar, con el DNS y certificados del piloto, credenciales y sesiones web, acceso móvil, límites del proxy, readiness, copia y restauración en un destino descartable.

Más detalles sobre el servidor en [Checklist previo a una instalación real](despliegue-checklist.md). La documentación del motor describe las [opciones de conexión de Supabase](https://supabase.com/docs/guides/database/connecting-to-postgres) y las [migraciones EF Core por proveedor](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/providers).

## Transferencia histórica y retorno

1. Confirmar por escrito qué base se autoriza como origen y qué recursos le corresponden. Acordar una ventana sin escrituras y una copia coordinada, cifrada y restaurable de MySQL, los archivos y el material de Data Protection. Conservar el artefacto evaluado y su configuración.
2. Crear un PostgreSQL descartable con la migración inicial. Diseñar y ensayar la carga a partir de una copia autorizada y aislada. Mantener claves primarias, foráneas, IDs de usuarios y roles con sus vínculos, hashes de Identity, folios, estado de documentos, marcas de auditoría, códigos y tokens QR. Resolver la coincidencia entre datos de catálogo iniciales y filas del origen antes de cargar. Conservar como pendientes los registros históricos sin institución hasta su clasificación autorizada. Normalizar fechas históricas con una regla UTC validada, UUID, JSON y valores nulos. Después de cargar IDs explícitos, ajustar las secuencias PostgreSQL al máximo usado y conservar los contadores de folios por año.
3. Comparar recuentos por tabla e institución, claves, integridad referencial, máximos de secuencia y hashes de archivos. Para documentos ya emitidos, validar que el PDF descargado conserva los bytes y que siguen respondiendo los enlaces QR impresos del dominio histórico. Confirmar la política de sesiones y de operaciones pendientes con el anillo de claves. PostgreSQL usa comparaciones diferentes de la colación `utf8mb4` de origen. La equivalencia de búsquedas y unicidad con mayúsculas y acentos es un pendiente de aceptación.
4. Antes de habilitar escrituras en el destino, verificar que el proxy pueda volver a la instalación evaluada y que el origen y sus archivos sigan disponibles. Si ya hubo escrituras en PostgreSQL, detenerlas y conciliar los cambios con una decisión explícita antes de volver a dirigir el tráfico.

## Verificación local

Resultados registrados en esta rama con PostgreSQL 17.12 en Windows y datos creados para este ensayo. La base, los recursos, las claves y el navegador de prueba quedaron fuera del repositorio.

- Compilación de la solución y publicación local en Release de la API y la Web. Creación del esquema PostgreSQL desde cero. El SQL idempotente se aplicó dos veces en otra base ficticia y dejó una sola entrada de historial. `--sd-check-schema` comprobó el historial esperado y el alta inicial creó la primera cuenta ficticia con cambio obligatorio de contraseña.
- API `/health/ready` y Web `/health/live` respondieron 200. Se comprobó inicio de sesión desde la Web, cookies, login de los endpoints móviles, cambio de contraseña y renovación de tokens con invalidación del token antiguo.
- Altas de variable, institución y tipo documental, rechazo de clave duplicada, publicación de plantilla, emisión simultánea de tres documentos con folios distintos, reintentos idempotentes y reconciliación tras emitir. Se verificaron PDF descargable, consulta, código manual y enlace de QR en API y Web.
- Un Excel ficticio produjo dos documentos mediante el worker y permitió descargar el ZIP. La reemisión repetida devolvió el mismo documento, dejó historial y marcó el original como cancelado por QR. Una cuenta de consulta vio los documentos de su institución y otra recibió 404 al pedir un PDF ajeno.
- Regresión en MySQL 8.0.46 aislado con el proveedor predeterminado. Las 13 migraciones y el alta inicial terminaron correctamente, la API estuvo lista y se verificaron login, cambio de contraseña y escritura en catálogo.
- EF Core emitió avisos sobre el filtro global de la relación de folios y sobre consultas con límite sin orden. Aparecieron en ambos proveedores. El ensayo de emisión y el aislamiento local pasaron.
- Quedan pendientes la equivalencia de colaciones, la transferencia histórica, la prueba integral del servidor y Android físico. La comprobación local de los endpoints móviles usó HTTP en loopback y ejecutó el contrato de autenticación del cliente.
