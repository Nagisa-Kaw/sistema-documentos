[CmdletBinding()]
param([Parameter(Mandatory)][string]$ConfigPath)
. "$PSScriptRoot/../Operations/Common.ps1"
$config=Read-SDConfig $ConfigPath; $i=$config.installation
if($i.Database -notmatch '^[a-z][a-z0-9_]{0,63}$' -or $i.AppUser -notmatch '^sd_[a-z0-9_]{1,29}$' -or $i.MigrationUser -notmatch '^sd_[a-z0-9_]{1,29}$' -or $i.AppUser -eq $i.MigrationUser) { throw 'Identidades de instalación inválidas.' }
function SqlString([string]$Value) { if($Value.Length -lt 12 -or $Value -match '[\x00\r\n]') { throw 'Credencial inválida.' }; return "'"+$Value.Replace("'","''")+"'" }
$appPassword=SqlString $i.AppPassword; $migrationPassword=SqlString $i.MigrationPassword
# SQL travels through stdin, not process arguments. No root is configured for normal application operation.
$query=@"
SET SESSION sql_mode='NO_BACKSLASH_ESCAPES';
CREATE DATABASE IF NOT EXISTS ``$($i.Database)`` CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;
CREATE USER IF NOT EXISTS '$($i.AppUser)'@'127.0.0.1' IDENTIFIED BY $appPassword;
CREATE USER IF NOT EXISTS '$($i.MigrationUser)'@'127.0.0.1' IDENTIFIED BY $migrationPassword;
GRANT SELECT,INSERT,UPDATE,DELETE ON ``$($i.Database)``.* TO '$($i.AppUser)'@'127.0.0.1';
GRANT SELECT,INSERT,UPDATE,DELETE,CREATE,ALTER,INDEX,DROP,REFERENCES ON ``$($i.Database)``.* TO '$($i.MigrationUser)'@'127.0.0.1';
"@
$null=Invoke-SDMySql $i.AdminMySql ([IO.Path]::GetDirectoryName($ConfigPath)) '' $query
Write-Output 'BD y usuarios dedicados preparados; sin rotar credenciales de cuentas existentes.'
