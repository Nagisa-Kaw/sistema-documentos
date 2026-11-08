# Preproducción aislada — SistemaDocs 1.0

Este procedimiento prepara una instalación distinta de desarrollo y producción. No crea infraestructura, compra servicios, abre puertos ni despliega automáticamente. Antes de conectar usuarios externos faltan un dominio HTTPS definido, certificado válido para ese dominio, infraestructura asignada y una autorización de exposición. Sin dominio desplegado no se acredita un QR público de Internet.

## Configuración y recursos

Usar cuentas de servicio distintas, MySQL privado de acceso limitado, base `sistemadocs_preprod_<instancia>`, usuario de aplicación con SELECT/INSERT/UPDATE/DELETE y cuenta separada de mantenimiento. Mantener MySQL en loopback o red privada autorizada. Nunca reutilizar `sistema_documentos` ni la candidata limpia reservada para QA/preproducción.

Persistir fuera del paquete publicado: Storage, claves DataProtection protegidas mediante DPAPI o certificado, configuración cifrada `.sdc`, registros, respaldos y certificados privados. Las rutas deben ser distintas, sin enlaces/junctions y con permisos limitados al operador y las identidades de servicio. No escribir secretos en Git, YAML, argumentos de procesos ni artefactos CI.

Partir de `scripts/Preproduction/settings.template.json`, sustituir los marcadores mediante un proveedor seguro y generar la configuración con `scripts/Operations/New-Config.ps1`. Crear archivos separados para API y Web; el modelo de ejemplo no es una configuración activable. Definir `AllowedHosts` exactos, orígenes CORS HTTPS sin comodines y proxies conocidos explícitos. API/Web usan el mismo anillo del entorno para sus cookies; ningún anillo de producción se copia a QA.

`Documentos:PublicBaseUrl` corresponde a la URL Web de validación que realmente se desplegará. Los PDF ya emitidos conservan su URL; elegir el dominio antes de una emisión con validez real. La QA local usa datos ficticios y direcciones de loopback, sin validez oficial.

## Instalación reproducible y arranque

Fijar SDK .NET con global.json y publicar con `scripts/Installation/Publish-Windows.ps1`. Conservar manifest.json y contrastar todos los hashes con la versión probada. Instalar Chromium con `Install-Browser.ps1`: lee revisión y versión del paquete Playwright publicado, descarga la distribución oficial exacta a un destino nuevo y verifica el manifiesto. Antes de iniciar API, comprobar el navegador de forma aislada con sus controles de seguridad habilitados; después comprobar /health/ready de API.

Aplicar migraciones y probar la cuenta administrativa conforme a `aislamiento-institucional-1.0.md` antes de habilitar workers. No activar migraciones ni crear administradores durante un arranque normal. Configurar Windows services mediante los scripts existentes solo en el equipo destinado a preproducción y después de revisar su configuración efectiva. Web/API deben responder por HTTPS con certificados y nombres válidos; no usar opciones para ignorar errores TLS.

Para cada archivo cifrado, colocar el objeto `api` o `web` de la plantilla dentro de un objeto raíz `settings`, el mismo formato que leen los procesos. No cifrar la plantilla completa como si fuera un componente activable.

`Assert-Preproduction.ps1` revisa ese formato y la configuración estática sin escribir SQL ni recursos. Opcionalmente consulta salud con TLS del sistema: API expone `/health/ready`; Web expone `/health/live` y se comprueba aparte readiness de su dependencia API. Web no tiene readiness propio. Esta revisión no sustituye flujos funcionales ni verifica por sí sola el aislamiento efectivo del proceso.

## Operación, respaldo y recuperación

Registrar identificador de entorno, UUID MySQL, proceso/puerto, rutas, versión del código y manifiestos del paquete. /health/live confirma proceso; /health/ready exige MySQL, Storage, claves, migraciones y Chromium. Supervisar errores de worker, cola, agotamiento de capacidad, espacio, certificados próximos a expirar y fallos de respaldos. No registrar tokens QR, cookies, contraseñas ni valores documentales.

Reutilizar Backup.ps1 y Verify-Backup.ps1 para conservar SQL + Storage + DataProtection como conjunto; ensayar Restore-QA.ps1 en un destino nuevo y acreditar equivalencia antes de declarar recuperación operativa. No sobrescribir un entorno existente. Mantener los manifiestos y el resultado del ensayo de restauración junto con la versión.

Tras reinicio de API, la reconciliación usa el identificador original persistido y claves del entorno. Tras reinicio del worker, las reservas y documentos confirmados permanecen en MySQL. Un fallo de respuesta posterior a COMMIT conserva el PDF hasta conocer el resultado; un archivo huérfano no demuestra por sí mismo que una emisión fracasó. No borrar recursos de resultado ambiguo. Tras reiniciar el servidor, verificar readiness y permisos administrativos antes de reanudar la cola.

## Condiciones pendientes de activación externa

Dominio y alcance, certificados de confianza, servidor y capacidad, cuenta operativa y políticas de recuperación, permisos de exposición, clasificación histórica y usuarios institucionales. No se declara instalación de producción ni validación pública real por disponer de un ejemplo de configuración o de servicios locales saludables.
