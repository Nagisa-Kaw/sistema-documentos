# Backups conjuntos y restauración QA (Windows)

Implementación local del 5 de octubre de 2026. No es un despliegue ni autoriza push.
Scripts `scripts/Operations`: Backup, Verify-Backup, Retention, Restore-QA,
New-Config y Register-BackupTask. Requieren PowerShell 7 y herramientas MySQL 8.

## Qué se respalda y consistencia

Cada carpeta `backup_yyyyMMdd_HHmmss_guid8` contiene `mysql.sql`, `Storage/`,
`DataProtection/` y `manifest.json`: versión, fecha UTC, BD, modo de protección,
ruta relativa, bytes y SHA-256 de cada archivo. `.pending` no es un éxito.
Solo se renombra a definitivo después de verificar el conjunto completo.

El respaldo pausa los servicios API/Web configurados, sin detener MySQL. Rechaza
instancias API/Web no controladas: un `single-transaction` de MySQL por sí solo no
garantiza consistencia con archivos que se están escribiendo. Un lock de archivo
impide ejecuciones simultáneas. En `finally` se reanudan los servicios que estaban
activos; readiness debe comprobarse posteriormente. Existe una breve indisponibilidad
durante la ventana; no se afirma backup en caliente.

El storage debe ser el **RootPath real**, por ejemplo `App_Data/recursos` en Development,
no una carpeta vacía ni solo el código. Las claves copiadas deben incluir su contexto
de descifrado: DPAPI CurrentUser exige la misma identidad/máquina; DpapiMachine exige
la misma máquina y ACL. Copiar XML no permite restaurar arbitrariamente en otra PC.
Para traslado a otro servidor, preparar protección Certificate y custodia/exportación
segura de su clave privada mediante un procedimiento aprobado; este script no exporta
automáticamente certificados privados ni master keys de Windows.

## Configuración privada

`New-Config.ps1` recibe un objeto JSON por `SISTEMADOCS_CONFIG_JSON`, generado por un
operador/proveedor de secretos, nunca por argumentos con contraseñas. Formato del objeto:

```text
backup:
  Root: carpeta externa de respaldos
  Database: sistema_documentos
  Storage: RootPath absoluto existente
  Keys: key ring absoluto existente
  Version: SHA/release del sistema
  ProtectionMode: Dpapi / DpapiMachine / Certificate
  Services: [SistemaDocumentos.Api, SistemaDocumentos.Web]
  MySql: {Host, Port, User, Password, BinDirectory}
  Retention: {Daily: 7, Weekly: 4, Monthly: 3}
```

Se almacena fuera del paquete/repositorio, con ACL privada y cifrado DPAPI LocalMachine
(`.sdc`); SYSTEM/Administradores y la cuenta operadora son de confianza. Las identidades
de servicios solo reciben acceso a su configuración específica. La máquina que cifró
el archivo debe poder descifrarlo: no es una configuración portable entre máquinas.
Credenciales de MySQL viajan a las herramientas en un options file efímero privado,
eliminado al finalizar, no en command line ni logs. Usar cuenta de respaldo/mantenimiento
con permisos aprobados; la cuenta runtime DML no basta para dump de rutinas/eventos.

```powershell
# El proveedor entrega el JSON en memoria; no guardarlo en un archivo versionado.
./scripts/Operations/New-Config.ps1 -Path C:/ProgramData/SistemaDocumentos/config/backup.sdc
Remove-Item Env:SISTEMADOCS_CONFIG_JSON -ErrorAction SilentlyContinue
./scripts/Operations/Backup.ps1 -ConfigPath C:/ProgramData/SistemaDocumentos/config/backup.sdc
./scripts/Operations/Verify-Backup.ps1 -BackupPath 'RUTA_ABSOLUTA_DEL_BACKUP'
```

Base local autorizada de respaldos:
`C:/Users/Jorge/Documents/SistemaDocumentos/RespaldosBD`. No se versionan dumps,
storage, claves, configuración protegida ni evidencias. El dump y los archivos de
backup están protegidos por ACL, **no cifrados como conjunto**: requieren BitLocker
o un repositorio cifrado para custodia/off-site real. No entregar esta carpeta públicamente.

## Retención conservadora

Conserva la unión de las últimas 7 fechas diarias, 4 semanas ISO y 3 meses, tomando
el backup más reciente de cada intervalo; siempre conserva el más reciente.
Se filtra **por base de datos**, además del patrón de nombre y manifiesto verificado.
No elimina archivos históricos `pre-*`, ZIP/SQL sueltos, `.pending`, backups corruptos
ni otras BD. No sigue junctions ni acepta raíz de volumen/perfil. No elimina fuera
del Root resuelto. El modo por defecto es simulación; aplicar requiere `-Apply`.

```powershell
./scripts/Operations/Retention.ps1 -Root 'DIRECTORIO_ABSOLUTO' -Database sistema_documentos
./scripts/Operations/Retention.ps1 -Root 'DIRECTORIO_ABSOLUTO' -Database sistema_documentos -Apply
```

QA detectó y corrigió mezcla de BD en retención y ordenamiento de representantes por
fecha. El primer respaldo **nuevo de esta fase**, no uno previo, fue eliminado por la
primera versión de retención; fue reconstruido y verificado desde la fuente principal
intacta (101 archivos del conjunto), después de corregir el algoritmo.
Fixtures sintéticas verifican simulación, eliminación acotada, conservación de otra BD
y carpetas anteriores, corrupción y traversal. No se ejecutó una poda sobre backups anteriores.

## Task Scheduler

Desde consola elevada y desde los scripts del paquete publicado:

```powershell
./scripts/Operations/Register-BackupTask.ps1 -ConfigPath C:/ProgramData/SistemaDocumentos/config/backup.sdc -PowerShellPath 'RUTA_ESTABLE/pwsh.exe' -TaskName SistemaDocumentos-Backup -At 02:00
Get-ScheduledTask -TaskName SistemaDocumentos-Backup
Get-ScheduledTaskInfo -TaskName SistemaDocumentos-Backup
Start-ScheduledTask -TaskName SistemaDocumentos-Backup
Disable-ScheduledTask -TaskName SistemaDocumentos-Backup
Enable-ScheduledTask -TaskName SistemaDocumentos-Backup
Unregister-ScheduledTask -TaskName SistemaDocumentos-Backup -Confirm
```

SYSTEM, sin usuario conectado, Highest, StartWhenAvailable, IgnoreNew, timeout 1 h.
El manifiesto verificado y `LastTaskResult=0` son la evidencia; un trigger registrado
no equivale a un backup ejecutado. QA realizó un trigger **Once** real, no un arranque
manual, sobre la copia restaurada y sus servicios. La tarea diaria QA de 02:00 se
registró deshabilitada: activar respaldos diarios reales después de aprobar la
instalación y su configuración/ventana. No confundir QA con protección diaria activada
de la instancia habitual de Visual Studio.

## Restaurar sin destruir

```powershell
./scripts/Operations/Restore-QA.ps1 -BackupPath 'BACKUP_ABSOLUTO_VERIFICADO' -ConfigPath 'CONFIG_PRIVADA.sdc' -Database sistema_documentos_restore_qa_nueva -Destination 'DESTINO_ABSOLUTO_NUEVO'
```

Solo permite prefijo QA, BD que no exista y carpeta nueva separada; rechaza un dump
con USE/CREATE DATABASE/DROP DATABASE. Verifica archivos antes y después. Si falla,
no sobrescribe la fuente ni borra restos QA: el operador revisa el intento incompleto.
Se requiere cuenta de mantenimiento, no runtime. Nunca usarlo para restaurar sobre
`sistema_documentos`.

QA restauró 65 documentos, 99 recursos, 9 plantillas, 9 usuarios y 4 roles. API/Web
publicadas leyeron la copia con cuenta DML dedicada; login, firma, PDF SHA, QR público,
migraciones y cookies de DPAPI CurrentUser tras reinicio comprobados. Claves originales
sin reescritura. La BD principal se compara con su baseline completo y recursos.

Referencias: [MySQL dump](https://dev.mysql.com/doc/refman/8.0/en/mysqldump.html),
[claves en reposo y alcance DPAPI](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/implementation/key-encryption-at-rest?view=aspnetcore-10.0).
