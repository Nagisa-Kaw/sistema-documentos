[CmdletBinding()]
param([Parameter(Mandatory)][string]$ConfigPath,[switch]$SkipRetention)
. "$PSScriptRoot/Common.ps1"
$config=Read-SDConfig $ConfigPath; $b=$config.backup
$backupPath=Assert-SDPath $b.Root
foreach($source in @($b.Storage,$b.Keys)) {
    $sourcePath=Assert-SDPath $source
    if($backupPath -eq $sourcePath -or $backupPath.StartsWith($sourcePath+'\',[StringComparison]::OrdinalIgnoreCase) -or $sourcePath.StartsWith($backupPath+'\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Storage, keys y backups deben ser carpetas separadas.' }
}
foreach($name in $b.Services) { if($name -notmatch '^SistemaDocumentos(?:-[a-zA-Z0-9-]+)?\.(Api|Web)$') { throw 'Solo se pueden detener servicios API/Web de SistemaDocumentos.' } }
$root=New-SDPrivateDirectory $b.Root
$lockPath=Assert-SDChild (Join-Path $root '.backup.lock') $root
$lock=[IO.File]::Open($lockPath,[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
$started=@(); $stage=''; $complete=''
try {
    # File-store and DB must represent the same quiet window. No live-copy claims.
    foreach($name in $b.Services) {
        $service=Get-Service -Name $name -ErrorAction SilentlyContinue
        if($service -and $service.Status -ne 'Stopped') { Stop-Service -Name $name; $service.WaitForStatus('Stopped',[TimeSpan]::FromSeconds(45)); $started += $name }
    }
    $running=@(Get-CimInstance Win32_Process | Where-Object { ($_.Name -in @('SistemaDocumentos.Api.exe','SistemaDocumentos.Web.exe')) -or ($_.Name -eq 'dotnet.exe' -and $_.CommandLine -match 'SistemaDocumentos\.(Api|Web)\.dll') })
    if($running.Count) { throw 'Hay API/Web fuera de los servicios controlados. Detén esas instancias antes del backup.' }
    $stamp=[DateTime]::UtcNow.ToString('yyyyMMdd_HHmmss')+'_'+[Guid]::NewGuid().ToString('N').Substring(0,8)
    $stage=Assert-SDChild (Join-Path $root ('backup_'+$stamp+'.pending')) $root
    $complete=Assert-SDChild (Join-Path $root ('backup_'+$stamp)) $root
    $null=New-SDPrivateDirectory $stage
    $null=Invoke-SDMySql $b.MySql ([IO.Path]::GetDirectoryName($ConfigPath)) $b.Database '' '' (Join-Path $stage 'mysql.sql')
    Copy-SDTree $b.Storage (Join-Path $stage 'Storage')
    Copy-SDTree $b.Keys (Join-Path $stage 'DataProtection')
    if(-not @(Get-ChildItem -LiteralPath (Join-Path $stage 'DataProtection') -Filter '*.xml' -File).Count) { throw 'El key ring está vacío.' }
    $manifest=@{ schema=1; kind='SistemaDocumentosBackup'; status='Staged'; utc=[DateTime]::UtcNow.ToString('O'); database=$b.Database; version=$b.Version; protectionMode=$b.ProtectionMode; files=@(Get-SDFileManifest $stage) }
    [IO.File]::WriteAllText((Join-Path $stage 'manifest.json'),($manifest | ConvertTo-Json -Depth 8))
    $null=Test-SDBackup $stage -AllowStaged
    $manifest.status='Verified'; [IO.File]::WriteAllText((Join-Path $stage 'manifest.json'),($manifest | ConvertTo-Json -Depth 8))
    if(Test-Path -LiteralPath $complete) { throw 'El destino de backup ya existe.' }
    Move-Item -LiteralPath (Assert-SDChild $stage $root) -Destination (Assert-SDChild $complete $root)
    if(-not $SkipRetention) { & "$PSScriptRoot/Retention.ps1" -Root $root -Database $b.Database -Daily $b.Retention.Daily -Weekly $b.Retention.Weekly -Monthly $b.Retention.Monthly -Apply | Out-Null }
    [pscustomobject]@{ status='Verified'; backup=$complete; files=$manifest.files.Count; utc=$manifest.utc } | ConvertTo-Json -Compress
} catch {
    if($stage -and (Test-Path -LiteralPath $stage)) { [IO.File]::WriteAllText((Join-Path $stage 'failure.json'),(@{status='Failed';errorType=$_.Exception.GetType().Name;location=$_.ScriptStackTrace} | ConvertTo-Json)) }
    throw 'Backup no completado. El conjunto pendiente no se considera válido.'
} finally { foreach($name in $started) { Start-Service -Name $name }; $lock.Dispose() }
