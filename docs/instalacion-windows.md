# Instalación reproducible Windows x64

Fase local sobre develop desde `e4c6c9a46e49852f8e3615bfc759f82770a7ed16`.
No despliegue definitivo, dominio, cloud, móvil ni push. Prueba en carpetas/BD QA,
sin Visual Studio y sin ejecutar aplicaciones desde bin/Debug.

## Prerrequisitos y artefactos

Windows x64 actualizado, MySQL 8 operativo, PowerShell 7 y herramientas MySQL.
El equipo de **publicación** requiere SDK .NET 10 y Git; el equipo runtime no requiere
SDK, Git ni Visual Studio: API net10/Web net8 se publican self-contained win-x64.
Instalar/licenciar las fuentes admitidas Arial y Times New Roman; no se redistribuyen
fuentes comerciales. Una fuente faltante es error, no sustitución silenciosa.
Elevación solo para cuentas/servicios/firewall/tareas/trust de certificado.

```powershell
./scripts/Installation/Publish-Windows.ps1 -OutputDirectory 'DESTINO_ABSOLUTO_NUEVO'
# Opcional: preparar primero paquete sin browser y descargarlo explícitamente:
./scripts/Installation/Publish-Windows.ps1 -OutputDirectory 'OTRO_DESTINO_NUEVO' -SkipBrowser
./scripts/Installation/Install-Browser.ps1 -ApiDirectory 'PAQUETE/Api' -Destination 'PAQUETE/Browser'
# Reutilizar una descarga pinneada ya verificada, sin descargar otra vez:
./scripts/Installation/Publish-Windows.ps1 -OutputDirectory 'RELEASE_NUEVA' -BrowserSource 'RELEASE_ANTERIOR/Browser'
# Desde PowerShell 7, obtener un prerequisito portable estable externo al proyecto.
./scripts/Installation/Install-PowerShell.ps1 -Destination 'PRERREQUISITO_ABSOLUTO_NUEVO'
```

El paquete lleva API/Web, dependencias self-contained, assets locales del editor,
renderer embebido, migraciones compiladas, scripts y manifiesto SHA/versión.
No App_Data, recursos reales, `.sdc`, secrets.json, SQL ni PFX. Fuente dirty se identifica
honestamente; no presentar ese paquete como otro commit. API csproj excluye App_Data
también de publicación, aunque Git ya lo ignore. No versionar releases ni browsers.
BrowserSource verifica todos los hashes/tamaños del manifiesto, el EXE y la versión/
revisión contra el Playwright de la nueva API; no admite una carpeta arbitraria de
Chrome ni sustituye el smoke tras actualizar.

## Browser fijado e independiente del desarrollador

Microsoft.Playwright .NET **1.63.0** (Apache-2.0) fija Chromium **153.0.8010.12**,
revisión 1243. El navegador administrado de la caché reprodujo `spawn UNKNOWN`;
no se demostró su causa ni se lo declara reparado. Alternativa explícita comprobada:
**Chrome for Testing win64 153.0.8010.12**, descargado desde el host oficial Google
por versión del registry incluido en Playwright. No usa User Secrets/Chrome global.
Instalador registra URL, versión, revisión, SHA del ZIP/EXE y archivos. Se probó el
binario limpio, el renderer real y exportaciones bajo cuenta virtual de servicio.
`-Provider Managed` permite la estrategia Playwright, pero no fue la aceptada en QA.
No hay fallback automático ni `--no-sandbox`: sandbox activo y render offline.

Chrome for Testing/Chromium mantienen sus licencias y avisos de terceros del proveedor;
no asumir que Apache-2.0 de Playwright licencia todo el browser. El paquete se descarga
para uso local, no se sube a GitHub. Instalación precisa acceso Internet; **render no**.
Una actualización de Playwright requiere nuevo browser y smoke, no modificar el pin al azar.

PowerShell portable **7.6.5** (MIT) se descarga de la release Microsoft oficial y
valida el SHA win-x64 publicado. No se registra una tarea apuntando a la caché Codex.
Si una PC solo tiene Windows PowerShell 5.1, instalar primero el MSI oficial de
PowerShell 7 (ver release enlazada), o extraer el ZIP oficial validando su hash;
los scripts de este proyecto requieren 7 y no son un bootstrap compatible con 5.1.
Microsoft.Extensions.Hosting.WindowsServices y ProtectedData **10.0.12**, MIT,
compatibles con los targets actuales. Auditoría NuGet directa/transitiva sin alertas
reportadas; esto no elimina riesgos JS ni constituye certificación general.

## Configuración fuera del paquete

Preferir `C:/ProgramData/SistemaDocumentos` para config, storage, logs y key ring y
una release separada de solo lectura. Crear directorios antes de iniciar y configurar
mediante `Operations/New-Config.ps1`; formato protegido descrito en backups-restauracion.
Un proveedor/entrada segura entrega `SISTEMADOCS_CONFIG_JSON` en memoria:

```text
settings (diccionario de claves .NET y valores string):
  ConnectionStrings:DefaultConnection (solo API; cuenta runtime dedicada)
  urls (HTTPS bind de Kestrel)
  AllowedHosts (lista explícita; nunca *)
  Kestrel:Certificates:Default:Path (PFX externo)
  Kestrel:Certificates:Default:Password (secreto)
  Documentos:PublicBaseUrl (origen HTTPS Web alcanzable desde clientes)
  Cors:AllowedOrigins:0 (origen HTTPS Web)
  Api:BaseUrl (origen HTTPS API alcanzable desde Web y navegador)
  Storage:RootPath (solo API necesita escribir)
  DataProtection:KeysPath (compartido API/Web)
  DataProtection:ProtectionMode (DpapiMachine para las dos cuentas virtuales)
  Rendering:ExecutablePath (EXE del Browser de esta release, externo a secretos Dev)
  Operations:LogDirectory (externo; JSONL diario sanitizado)
  Operations:ServiceName (SistemaDocumentos.Api / SistemaDocumentos.Web)
```

Se acepta `--sd-config CONFIG.sdc` o `SISTEMADOCS_CONFIG`. No contiene código/HTML
arbitrario. DPAPI LocalMachine + ACL, no configuración de secretos en appsettings.
Conservar los fail-fast Production de HTTPS/AllowedHosts/CORS/storage/keys/proxy/límites.
Proxy solo cuando exista uno real: KnownProxies/KnownNetworks explícitos, nunca /0.
Con acceso directo HTTPS QA no se confían forwarded headers.

## MySQL y migraciones

El config protegido de instalación contiene `installation`:
Database, AppUser, MigrationUser, AppPassword, MigrationPassword y AdminMySql
(Host/Port/User/Password/BinDirectory). Nombres `sd_*` distintos; passwords sin defaults.

```powershell
./scripts/Installation/Initialize-MySql.ps1 -ConfigPath 'INSTALL_CONFIG.sdc'
./scripts/Installation/Invoke-ApiCommand.ps1 -PackageRoot 'PAQUETE_ABSOLUTO' -ConfigPath 'API_MIGRATION_CONFIG.sdc' -Operation Migrate
```

Cuenta `@127.0.0.1` runtime: SELECT/INSERT/UPDATE/DELETE sobre una sola BD.
Cuenta migration distinta: añade CREATE/ALTER/INDEX/DROP/REFERENCES en esa BD.
Admin de mantenimiento solo provisiona/restaura, nunca operación normal. No abre3306
ni concede privilegios globales. No rota contraseñas existentes silenciosamente.
Migraciones explícitas desde el EXE publicado, no desde arranque ni un endpoint público.
QA limpia construida con las 11 migraciones actuales, sin migración nueva en esta fase.

## Primer Administrador

```powershell
./scripts/Installation/Invoke-ApiCommand.ps1 -PackageRoot 'PAQUETE_ABSOLUTO' -ConfigPath 'API_RUNTIME_CONFIG.sdc' -Operation Bootstrap
```

Solicita email y contraseña temporal con entrada protegida; también acepta variables
efímeras `SISTEMADOCS_BOOTSTRAP_EMAIL/PASSWORD` de un secret provider. No password en
argumentos/logs. Lock MySQL serializa bootstrap; si ya existe cualquier Administrador,
no crea otro ni promociona cuentas anteriores. Transacción + auditoría; cambio de
password obligatorio. Roles estructurales cuatro, sin usuarios Development.
Una migración histórica incluye una cuenta técnica no administradora; no se inventó
un nuevo usuario/cambio de schema para ocultarlo. Repetición QA: un solo Administrador.

## Servicios y permisos

En consola elevada, desde el paquete:

```powershell
./scripts/Installation/Install-Services.ps1 -PackageRoot 'PAQUETE_ABSOLUTO' -ApiConfig 'API.sdc' -WebConfig 'WEB.sdc'
Start-Service SistemaDocumentos.Api
Start-Service SistemaDocumentos.Web
Get-Service SistemaDocumentos.Api,SistemaDocumentos.Web
Invoke-RestMethod 'ORIGEN_API/health/ready'
Invoke-RestMethod 'ORIGEN_WEB/health/live'
```

WindowsServices nativo .NET: cuentas virtuales `NT SERVICE\SistemaDocumentos.Api/Web`,
no LocalSystem para aplicación, delayed-auto, reinicio 5/15/60 s tras fallo. Configura
Production y contentRoot del publish explícitos. Lectura/ejecución de release/browser;
Modify solo storage API, key ring y logs; lectura exacta del propio config/PFX.
Padres privados reciben únicamente atributos/traversal **no heredables**, no lectura
de archivos hermanos; necesario para comprobación anti-junction. Services solo admite
reaplicar permisos con `-ConfigureExisting` si binPath e identidad coinciden exactamente;
no reemplaza un servicio diferente.

API/Web comparten `SetApplicationName=SistemaDocumentos` y DpapiMachine para leer las
mismas cookies con cuentas virtuales distintas. Mantener claves fuera de releases.
DPAPI CurrentUser de Development no funciona bajo otra identidad; QA lo verificó con
Jorge, separado del key ring Machine nuevo de los servicios. No recifró XML históricos.
Logs: `application-yyyyMMdd.jsonl`; eventos propios sanitizados, sin scopes/SQL/token
ni stack traces. Definir retención/custodia de logs antes de producción (no se añadió
un sistema de logs externo).

## HTTPS y LAN QA

`New-QaCertificate.ps1 -Destination 'TLS_QA_NUEVO' -LanAddress 'IP_LAN_REAL'`, con
password PFX por `SISTEMADOCS_QA_CERT_PASSWORD`, crea raíz QA 30 días y leaf 14 días.
Certificado SAN IP/localhost/sistemadocs-qa.local, PFX privado externo. Trust de raíz
temporal requiere confirmación; servicios pueden usar `-QaRootCertificate ROOT_QA.cer`
para trust LocalMachine. No desactivar validación TLS en la aplicación.

Compartir a la otra PC **solo** root-qa.cer y acceso QA por medio privado; nunca PFX.
Instalar raíz pública en usuario actual/Trusted Root allí. API/Web/public QR deben
usar la IP LAN elegida por el operador, no localhost. No es producción: IP dinámica,
HTTPS real/renovación/dominio siguen pendientes. QR históricos conservan su URL original
y no se regeneran para simular accesibilidad LAN.

```powershell
./scripts/Installation/Set-Firewall.ps1 -Ports 7443,7444 -Profile Private
# Si la interfaz QA está clasificada Public, autorización explícita e interfaz limitada:
./scripts/Installation/Set-Firewall.ps1 -Ports 7443,7444 -Profile Public -InterfaceAlias 'Wi-Fi'
./scripts/Installation/Set-Firewall.ps1 -Action Remove -Ports 7443,7444
```

Solo LocalSubnet y puertos HTTPS concretos; no cambia el perfil de red ni abre VPN,
3306 ni firewall global. Revertir trust QA con el thumbprint exacto, no borrar certificados
por nombre amplio: `Remove-Item Cert:/CurrentUser/Root/THUMBPRINT_QA` (y LocalMachine,
elevado, si se importó ahí). Eliminar solo los servicios/tareas QA después de aprobación.

## QA dirigida, límites y actualización

Instalación limpia desde publish self-contained: migrate → bootstrap → login obligatorio
cambio → readiness200 → Usuarios → restart/cookie persistente. Restore separado: 65 docs,
99 recursos, versiones, usuarios, firmantes, PDF/SHA/QR y DPAPI original intactos.
Servicios QA: 91 comprobaciones, siete documentos **solo en restoreQA**, visual/Oficio,
firma/sello, lote5 background, PDF, PNG/JPG, ZIP/combinado/folios/XLSX, editor y pantallas.
Siete QR nuevos y uno histórico decodificados físicamente, PDFs rasterizados e inspeccionados;
servicios reiniciados realmente, siete SHA/cookies/key XML conservados. Build0/0 y EF
sin cambios. No se volvió a generar 1000. Otra PC real comprobó login, cambio obligatorio
de contraseña y Dashboard (fotos del operador); confirmó posteriormente HTTPS sin
advertencia, PDF/descarga, enlace público QR, código manual, buscador y emisión individual.
El documento LAN quedó persistido como `CQAN-2026-000097` en la base restaurada aislada,
adicional a los siete documentos del smoke. La primera advertencia «No seguro» desapareció
según el operador después de instalar la raíz pública y reiniciar Opera. Solo se instala
el CER en el cliente, nunca el PFX privado. No hubo prueba física con teléfono ni cámara:
el enlace público y la decodificación automática del QR no equivalen a escaneo móvil.
Pruebas HTTP de Playwright Node usan ignoreHTTPSErrors solo en el harness porque Node
no usa el trust store Windows; Chrome y HttpClient .NET prueban TLS sin bypass.

Upgrade: backup verificado → detener servicios → guardar release anterior → publicar
otra carpeta → revisar/aplicar migraciones con cuenta separada → cambiar binPath mediante
operador (no sobreescribir la release anterior) y renovar ACL → arrancar → readiness/smoke.
Config/storage/keys quedan externos. Rollback de binarios solo si el schema es compatible;
si hubo cambio incompatible, restaurar **conjuntamente** DB/storage/keys mediante plan
aprobado, nunca un restore parcial sobre principal. No se construyó auto-update ni se
afirma una migración inversa probada; el restart real sí fue probado, no reboot de Windows.

Pendientes: Linux, certificado/dominio/servidor real, operación multi-máquina del key
ring, cifrado off-site, parches/soporte Web net8/EF9, dimensionamiento y retención de logs.
Quill **2.0.3** advisory **GHSA-v3m3-f69x-jf25 / CVE-2025-15056** permanece riesgo de
producción documentado en `editor-oficios.md`: Delta/listas cerradas/sanitización siguen
activas, sin cambio arbitrario de versión ni mitigación declarada como parche upstream.

Referencias: [WindowsServices .NET](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/windows-service?view=aspnetcore-10.0),
[browser por versión Playwright](https://playwright.dev/dotnet/docs/browsers),
[Chrome for Testing](https://github.com/GoogleChromeLabs/chrome-for-testing),
[PowerShell 7.6.5 y hashes oficiales](https://github.com/PowerShell/PowerShell/releases/tag/v7.6.5).
