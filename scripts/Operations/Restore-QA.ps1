[CmdletBinding()]
param([Parameter(Mandatory)][string]$BackupPath,[Parameter(Mandatory)][string]$ConfigPath,[Parameter(Mandatory)][string]$Database,[Parameter(Mandatory)][string]$Destination)
. "$PSScriptRoot/Common.ps1"
if($Database -notmatch '^sistema_documentos_restore_qa(?:_[a-z0-9]+)?$') { throw 'Restore solo permite una BD QA con el prefijo seguro.' }
$m=Test-SDBackup $BackupPath; $config=Read-SDConfig $ConfigPath
$sqlPath=Join-Path $BackupPath 'mysql.sql'
if(Select-String -LiteralPath $sqlPath -Pattern '^\s*(USE\s|CREATE\s+DATABASE|DROP\s+DATABASE)' -Quiet) { throw 'El dump no puede seleccionar ni crear otra BD.' }
if($Database -eq $m.database -or (Test-Path -LiteralPath $Destination)) { throw 'No se permite restaurar encima de la fuente ni de una carpeta existente.' }
$mysql=$config.backup.MySql; $private=[IO.Path]::GetDirectoryName($ConfigPath)
$exists=Invoke-SDMySql $mysql $private '' "SELECT COUNT(*) FROM information_schema.SCHEMATA WHERE SCHEMA_NAME='$Database';"
if($exists -ne '0') { throw 'La BD QA ya existe; no se borrará ni sobrescribirá.' }
$destinationRoot=Assert-SDPath $Destination; $sourceRoot=Assert-SDPath $config.backup.Storage
if($destinationRoot -eq $sourceRoot -or $destinationRoot.StartsWith($sourceRoot+'\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Destino aislado obligatorio.' }
$null=New-SDPrivateDirectory $destinationRoot
$null=Invoke-SDMySql $mysql $private '' ('CREATE DATABASE `'+$Database+'` CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;')
$null=Invoke-SDMySql $mysql $private $Database '' $sqlPath
Copy-SDTree (Join-Path $BackupPath 'Storage') (Join-Path $destinationRoot 'Storage')
Copy-SDTree (Join-Path $BackupPath 'DataProtection') (Join-Path $destinationRoot 'DataProtection')
foreach($file in $m.files | Where-Object { $_.path -ne 'mysql.sql' }) {
    $p=Assert-SDChild (Join-Path $destinationRoot $file.path) $destinationRoot
    if((Get-FileHash -LiteralPath $p).Hash.ToLowerInvariant() -ne $file.sha256) { throw 'SHA incorrecto en restore QA.' }
}
[pscustomobject]@{ status='Restored'; database=$Database; storage=(Join-Path $destinationRoot 'Storage'); keys=(Join-Path $destinationRoot 'DataProtection'); protectionMode=$m.protectionMode } | ConvertTo-Json -Compress
