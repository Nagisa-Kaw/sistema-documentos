# SistemaDocs 1.0.1 · Distribución Windows

El instalador configura un servidor x64. Los usuarios trabajan desde el navegador y, cuando haya una compilación móvil autorizada, desde Android. El servidor ejecuta API y Web como servicios de Windows. Ambos se publican en Release con sus runtimes .NET. El instalador descarga el navegador que usa la API para generar documentos.

## Topologías

### Servidor independiente por institución

Cada institución administra su instalación, DNS, certificado, MySQL, almacenamiento, claves, copias y cuentas. Disponer una instalación por servidor o VM. Middleware y permisos institucionales se aplican también en este modo. El asistente crea la primera institución. TI conserva un único catálogo institucional en esta topología.

~~~mermaid
flowchart LR
  CA["Navegadores de A"] -->|HTTPS| WA["Servidor A · Web y API"]
  WA --> DA["MySQL, Storage, claves y respaldo A"]
  CB["Navegadores de B"] -->|HTTPS| WB["Servidor B · Web y API"]
  WB --> DB["MySQL, Storage, claves y respaldo B"]
~~~

### Servidor central

Una sola pareja Web/API, una instancia MySQL, un árbol de Storage y una operación de recuperación. El administrador global incorpora instituciones desde el catálogo y asigna a cada usuario. El servidor carga los permisos desde MySQL. Las cuentas institucionales tienen acceso a su propia institución. Las cuentas sin institución activa quedan bloqueadas salvo autorización global explícita de un Administrador.

~~~mermaid
flowchart LR
  A["Institución A"] -->|HTTPS| H["Web y API centrales"]
  B["Institución B"] -->|HTTPS| H
  H --> P["Identidad y ámbito institucional por solicitud"]
  P --> D["MySQL y Storage compartidos"]
  D --> R["Respaldo central"]
~~~

El modelo central comparte el dominio de confianza de administradores, servidor y respaldos. La recuperación de una sola institución requiere un procedimiento especializado. El flujo estándar restaura el conjunto completo. Los documentos históricos sin clasificar requieren revisión explícita. Consulta [aislamiento institucional](aislamiento-institucional-1.0.md).

## Matriz de entornos

Orígenes ilustrativos, con dominios reservados. El ejemplo de producción requiere los nombres registrados reales, un certificado válido y acceso comprobado. El modo directo usa puertos distintos para Web y API, incluso con nombres DNS diferentes.

| Entorno | Independiente | Central | Datos y confianza |
|---|---|---|---|
| Desarrollo | Orígenes de desarrollo del repositorio | Instancia local con instituciones ficticias | Secretos de desarrollo y DB de desarrollo aislada |
| QA | Web https://localhost:7443 y API https://localhost:7444 | Mismos orígenes de laboratorio, con A y B en una base exclusiva de QA | Puerto MySQL de loopback propio, base con prefijo sd_, CA de laboratorio, datos sintéticos |
| Producción | Web https://docs.a.example.org:8443 y API https://api.a.example.org | Web https://docs.example.org:8443 y API https://api.example.org | CA confiable, TLS MySQL, credenciales por entorno, respaldos privados |
| LAN institucional | Web https://docs.a.example.org:8443 y API https://api.a.example.org mediante DNS interno | Orígenes del centro mediante DNS institucional | CA confiable en servidor y equipos gestionados. Probar desde otra estación |

| Recurso | Independiente | Central |
|---|---|---|
| Servicios | Una pareja por servidor institucional | Una pareja en el servidor central |
| MySQL | Base, cuentas y permisos dedicados por instalación | Una base de la plataforma con ámbito lógico por institución |
| Storage, claves y respaldos | Custodia y restauración institucional | Custodia central, acceso administrativo restringido |
| Administración | Administrador nominativo de la instalación | Operador global explícito y cuentas acotadas por institución |
| Navegadores | Abren la URL Web de la institución | Abren una sola URL Web central |
| Android Release | Una compilación por origen API institucional | Una compilación con el origen API central |

## Requisitos para el servidor

El instalador requiere Windows 11 o Windows 10 x64 con elevación de administrador. La instalación desde cero se verificó en VirtualBox con Windows 11 x64. Windows 10 x64 tiene pendiente la prueba integral. Reserva al menos 3 GB libres en el volumen de instalación y en el temporal, además del espacio para documentos y copias. Para operación institucional, usa un Windows que reciba actualizaciones de seguridad.

| Componente | Qué hace el asistente |
|---|---|
| Windows PowerShell 5.1 | Usa el componente incluido con Windows para iniciar y registrar el diagnóstico. |
| PowerShell 7 x64 | Reutiliza 7.4 o posterior en Archivos de programa. Si falta, instala silenciosamente el MSI oficial 7.6.10 incluido en el candidato. |
| Microsoft Visual C++ x64 | Comprueba el registro de la versión v14. Si falta o es demasiado antigua, ejecuta el redistribuible oficial en modo silencioso. |
| MySQL Community 8.4.13.1 x64 | Descarga y verifica el MSI de Oracle. Extrae una imagen administrativa y aprovisiona un servicio dedicado de Windows, con un puerto propio de loopback y TLS. También admite una base vacía preparada por TI. |
| API y Web .NET | El EXE incorpora dos publicaciones self-contained. |
| Motor de PDF | Descarga Chrome for Testing 153.0.8010.12, fijado por Playwright, para el piloto con contenido sintético o de confianza. En reparación, reutiliza la copia existente cuando pasa la verificación. |
| TLS de laboratorio | Genera una CA temporal para esta VM, confía en ella en Windows y emite un certificado para localhost. Es válido durante 30 días. |
| TLS institucional | TI aporta DNS, PFX con clave privada y SAN para ambos orígenes, confianza de la cadena y reglas de red según el alcance. |
| Institución y cuenta inicial | Se capturan en el asistente. La cuenta global debe cambiar la contraseña temporal en el primer acceso. |

La primera instalación requiere acceso a las URLs oficiales de Microsoft, Oracle y Google. La compilación con el MSI incluido puede instalar PowerShell desde el EXE. El instalador usa HTTPS, SHA-256 fijados y Authenticode del editor para el MSI de PowerShell, el redistribuible VC++ y el MSI de Oracle. El ZIP de Google se comprueba contra el SHA-256 del artefacto oficial obtenido al construir y contra el manifiesto por archivo. Google no aporta Authenticode válido para ese navegador de pruebas. El MSI de PowerShell se incluye intacto y conserva su licencia y avisos. Visual C++, MySQL y el navegador se obtienen directamente de sus proveedores.

PowerShell se publica bajo [MIT y avisos de terceros](https://github.com/PowerShell/PowerShell/tree/v7.6.10). Para un medio desconectado con MySQL, la redistribución exige revisar GPL y código fuente correspondiente, o una licencia OEM si aplica. La recuperación de Visual C++ directamente desde el proveedor evita incorporar su instalador a esta distribución. Chrome for Testing se obtiene de Google para el piloto. Antes de una publicación institucional, validar la política de mantenimiento, la versión del motor y sus términos para el contenido real. [Licencias MySQL](https://www.mysql.com/about/legal/licensing/oem/) · [Visual C++](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist) · [Chrome for Testing](https://developer.chrome.com/docs/automation-and-testing/chrome-for-testing)

MySQL dedicado genera secretos aleatorios en el equipo. Separa las cuentas de operación, migración y respaldo. Restringe la cuenta de operación a SELECT, INSERT, UPDATE y DELETE, exige TLS y retira la cuenta de migración tras el alta. Conserva las credenciales de operación y respaldo con DPAPI de máquina y permisos de Windows. Detecta colisiones con el servicio o los directorios administrados. Otras instalaciones de MySQL pueden coexistir.

## Construcción del instalador

Preparar SDK .NET 10, PowerShell 7 e Inno Setup en el equipo de compilación. Usar un directorio de salida nuevo. La publicación descarga el navegador fijado si no se proporciona un BrowserSource verificado. El constructor permite pasar PublishedPackage para reutilizar un paquete Release verificado. Con PowerShellMsi, valida y agrega el MSI oficial al EXE, junto con su licencia y avisos. Una compilación sin PowerShellMsi descarga también PowerShell desde GitHub al instalar.

~~~powershell
./scripts/Distribution/Build-Installer.ps1 -OutputDirectory 'C:\QA\salida-nueva' -CompilerPath 'C:\Herramientas\Inno\ISCC.exe'
~~~

El directorio contiene el EXE, el runtime publicado, los insumos de compilación y un registro con SHA-256 y estado de Authenticode. Los valores de origen incluyen el commit base y si había cambios sin confirmar. Para una entrega formal, construir desde un candidato limpio, revisar los avisos de terceros y firmar tanto el instalador como el desinstalador con sello de tiempo. Conservar el SHA-256 final y verificar el editor en otra máquina.

## Instalación inicial

1. Ejecuta el EXE y concede la elevación de administrador. El asistente comprobará los componentes de Windows y descargará los que falten. Si Windows solicita reiniciar por un MSI, vuelve a abrir el mismo EXE tras reiniciar.
2. En una VM limpia, elige **Laboratorio local**. Escribe el nombre de una institución ficticia, un correo de prueba y una contraseña temporal robusta de al menos 12 caracteres. Confirma el alcance global de la primera cuenta. Esta opción aprovisiona una base nueva en el MySQL dedicado y usa HTTPS de loopback.
3. Para **Institucional**, elige el modo, los orígenes HTTPS, el PFX y la IPv4 de escucha con TI. Autoriza la creación de una base vacía exclusiva. Usa **MySQL dedicado de SistemaDocs** para aprovisionamiento automático. En **MySQL gestionado por TI**, proporciona las dos cuentas dedicadas y, si el servidor es remoto, la CA PEM.
   - **Supabase (PostgreSQL en la nube)** está disponible en ambos entornos. Pide la URI de **Session pooler** (Supabase > Connect), la contraseña de la base y el certificado `prod-ca-2021.crt` (Project Settings > Database > SSL Configuration > Download certificate; por omisión se busca en Descargas). Elige **Conectar a una base que ya tiene datos de SistemaDocs** para sumar un servidor a una base en uso: no se crea administrador ni institución, solo se comprueba que el esquema coincide (`--sd-check-schema`) y se entra con las cuentas existentes. Con **Base vacía** se crean las tablas en el esquema `sistemadocs` de la base `postgres` (`--sd-migrate-empty --sd-managed-postgres`) y el administrador inicial. La conexión usa `SSL Mode=VerifyFull` con esa CA y un pool de 6 conexiones para el límite del plan. El certificado queda en `Private\supabase-ca.crt`, con lectura solo para el servicio de la API.
4. El instalador valida el paquete, aplica las migraciones al esquema vacío, crea la cuenta inicial y arranca los servicios. Para laboratorio abre [SistemaDocs local](https://localhost:7443/Cuenta/Login) en la misma VM. Cambia la contraseña inicial al entrar. La API de laboratorio responde en [la comprobación de disponibilidad](https://localhost:7444/health/ready).
5. Para la aceptación institucional, repite el acceso desde otro equipo autorizado con el DNS y certificado definitivos. Comprueba el cambio obligatorio, permisos, carga de recursos, generación y descarga de PDF, enlace QR, respaldo y restauración.

| Ubicación | Contenido |
|---|---|
| C:\Program Files\SistemaDocs\Installer | Control y desinstalador |
| C:\Program Files\SistemaDocs\Releases | API, Web y motor de renderizado por publicación |
| C:\ProgramData\SistemaDocs-Distribucion\Private | Configuración DPAPI de máquina, PFX, CA MySQL y estado |
| C:\ProgramData\SistemaDocs-Distribucion\Storage | Documentos y recursos |
| C:\ProgramData\SistemaDocs-Distribucion\Keys | Claves compartidas por API y Web |
| C:\ProgramData\SistemaDocs-Distribucion\Logs | Registros de API y Web |
| C:\ProgramData\SistemaDocs-Distribucion\Backups | Respaldos locales verificados |
| C:\ProgramData\SistemaDocs-Distribucion\setup.log | Fases, diagnóstico redactado y resultado |
| C:\ProgramData\SistemaDocs-Distribucion\MySQL | Datos, configuración, estado DPAPI y registro de la instancia dedicada |

El registro de ProgramData está disponible desde una sesión de administrador. Si falla el arranque antes de que Windows pueda abrir ese registro, el instalador señala la ruta del registro de Inno Setup. Los instaladores de dependencias escriben registros separados en la misma carpeta administrada.

Para comprobar HTTPS en laboratorio, usa el navegador de la VM y la comprobación del asistente. Algunas herramientas con Schannel, como el curl incluido en Windows, exigen comprobar la revocación y pueden rechazar la CA temporal sin un punto de revocación publicado. Los certificados institucionales deben cumplir los requisitos de cadena, nombre y revocación de TI.

Mantener los archivos privados fuera de repositorios y de carpetas compartidas. Monitorizar Windows Services, renovación TLS, API readiness, errores, capacidad y antigüedad de la última copia. Considerar los logs de acceso, auditoría y documentos datos privados. Los sondeos de salud no sustituyen una prueba de autenticación y generación. Limitar las reglas de red a destinos y puertos HTTPS necesarios y autorizar la conexión MySQL exclusivamente entre servidor y base. Un proxy o balanceador es una operación de TI con configuración de encabezados reenviados y orígenes explícitos. El asistente implementa HTTPS directo.

## Reparación, actualización y retirada

- **Reparación.** Ejecutar nuevamente el mismo paquete. El asistente verifica su manifiesto, recompone la publicación si se dañó y reaplica el registro de servicios para esa instalación.
- **Actualización sin cambios de esquema.** Ejecutar el paquete nuevo. Si el historial EF difiere del contenido del paquete, la operación se cancela antes de retirar la versión anterior. Con un esquema idéntico, la instancia dedicada usa automáticamente su cuenta de respaldo. Para un servidor de TI, proporciona la cuenta de respaldo. El instalador detiene los servicios, crea y verifica el respaldo de SQL, Storage y Keys, y activa la nueva publicación. Si falla el arranque o HTTPS, intenta recuperar los servicios de la versión anterior. Conservar el respaldo aun cuando la reversión de binarios funcione. Con Supabase no se pide cuenta de respaldo: la base se respalda en Supabase y el instalador copia Storage y Keys en `Backups\archivos-<versión>-<fecha>` antes de cambiar de versión.
- **Actualización con migraciones.** Restaurar SQL, Storage y Keys en QA, ejecutar migraciones explícitas con cuenta dedicada y comprobar integridad, usuarios e instituciones. Diseñar ventana de mantenimiento y rollback conjunto antes de aplicarla al destino. La automatización de migraciones sobre una base existente queda fuera de este MVP.
- **Desinstalación.** Usar Aplicaciones instaladas en Windows. Se quitan servicios propios y binarios de la carpeta administrada. Se retira la confianza de la CA local de laboratorio. Persisten MySQL, Storage, claves, registros, configuración y copias. Una reinstalación conserva el contrato de datos existente y verifica el esquema. Si TI programa tareas de respaldo o reglas de red por separado, administrarlas con su procedimiento.
- **Operación interrumpida.** Vuelve a ejecutar el mismo EXE. En un alta nueva con MySQL dedicado, se archiva la configuración incompleta, se preserva la base anterior y se usa un esquema nuevo vacío. En operaciones con una base de TI o un cambio de versión pendiente, conserva el marcador y solicita a TI que compruebe la versión y los servicios activos antes de reintentar.
- **Restauración.** Usar [la guía de respaldo y restauración](backups-restauracion.md). Copiar las copias verificadas a almacenamiento cifrado externo con control de restauración y ejercicios periódicos. DPAPI de máquina liga la configuración y el key ring al servidor de origen. Planificar custodia de certificados y un procedimiento probado para otra máquina. Nunca restaurar solo SQL sobre un Storage o key ring de otro punto de recuperación.

## Aislamiento para la aprobación central

Crear A y B con datos exclusivamente sintéticos. Asignar usuarios distintos con el mismo rol, sin permiso global. Comprobar acceso propio y denegación cruzada de listados y acceso directo por ID para instituciones, documentos, datos, PDFs, recursos, lotes, plantillas y auditoría. Verificar revocación de acceso al cambiar la asignación o desactivar una cuenta, incluidos workers. Usar una cuenta Administrador sin autorización global para comprobar que el rol por sí solo no amplía su ámbito. La validación pública por QR tiene su propio contrato y debe exponer solo los datos públicos previstos.

## Android

Construir el Release mediante productionApiUrl, con el DNS HTTPS verificado por institución en modo independiente o un único DNS central en el modo Central. El build de producción exige puerto 443 y bloquea una dirección local o de laboratorio. API y Web pueden usar puertos diferentes en la instalación directa. Antes de compilar y firmar, verificar DNS, cadena pública, acceso móvil y rutas QR desde fuera de la LAN si ese es el alcance acordado. En QA usar el mecanismo Debug de origen de pruebas y CA temporal. Consulta [Mobile 2.0](../mobile/SistemaDocumentos.Android/docs/MOBILE-2.0.md).

## Verificación con datos sintéticos

El ensayo usa los binarios publicados y crea un MySQL de loopback con directorio propio y contraseñas efímeras. El cliente de prueba verifica HTTPS contra su CA explícita y por nombre. El ensayo no utiliza el Administrador de servicios. Usa una carpeta de evidencia nueva y el directorio binario del proveedor MySQL.

~~~powershell
./tests/Instalacion/distribution-qa.ps1 -Package 'C:\QA\salida-nueva\runtime' -EvidenceDirectory 'C:\QA\evidencia-nueva' -MySqlBin 'C:\QA\MySQL-8.4.13.1\bin'
~~~

En un host con otras instancias de SistemaDocs, el ensayo comprueba que el respaldo integrado aborta y verifica por separado la copia de la base sintética detenida. Calificar el instalador en una VM dedicada y elevada con una cadena TLS confiable, sin otras instancias. Probar desde el EXE la instalación, identidades y permisos efectivos, reparación, actualización, rollback, desinstalación, reinstalación con datos recuperados, y una restauración completa. Conservar hashes y evidencia sin contraseñas. Ejecutar navegación autenticada desde otra estación y el alcance documental completo antes de aceptar producción.
## Procedencia del candidato v1.0.1-rc1

El EXE de 265215759 bytes tiene SHA-256 `52e47d070d4dcbe00c446b36bd11b09662786483e70a9c793bba2b604466a865`. La publicación de la aplicación identifica el paquete `2d0b5cbb7c190ac2783691a3` y registró la base `b2e6098` con cambios locales. El commit `ba702dc54ce437ee7825d512a3509cbdd912b059` conserva el código de la aplicación y la copia de scripts incluida dentro de esa publicación. La revisión posterior contiene los controladores del asistente r4 que Inno ejecuta e instala. Para reconstruir una distribución equivalente se prepara primero el runtime de la primera revisión y después se usa `-PublishedPackage` y el MSI oficial de PowerShell en la segunda. Una publicación nueva genera metadatos y fechas nuevos.

Para el cierre se cotejaron 200 documentos fuente de API/Web mediante las huellas de depuración, 244 archivos de configuración y recursos publicados con sus originales y 1094 entradas con el manifiesto. Se compararon los controladores externos con los insumos de compilación y se recompiló el EXE con el archivo ISS, el mismo compilador y los insumos archivados. El resultado coincidió byte a byte por SHA-256. El EXE, los registros privados y el paquete de compilación se custodian fuera del historial Git.

La descarga privada se encuentra en [la versión candidata](https://github.com/Nagisa-Kaw/sistema-documentos/releases/tag/v1.0.1-rc1). Incluye ambos manuales en Word y PDF, los avisos de terceros y el archivo de huellas. Es una entrega de piloto para contenido de confianza. Requiere conexión a Internet en la primera instalación.
