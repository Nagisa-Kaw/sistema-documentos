# Requires PowerShell 7 on Windows. No credentials are emitted or placed in process arguments.
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Assert-SDPath([string]$Path) {
    if (-not [IO.Path]::IsPathFullyQualified($Path)) { throw 'Se requiere una ruta absoluta.' }
    $full = [IO.Path]::GetFullPath($Path).TrimEnd([IO.Path]::DirectorySeparatorChar)
    if ($full -eq [IO.Path]::GetPathRoot($full).TrimEnd('\') -or $full -eq [Environment]::GetFolderPath('UserProfile')) { throw 'Ruta demasiado amplia.' }
    for ($item=$full; $item; $item=[IO.Path]::GetDirectoryName($item)) {
        if ((Test-Path -LiteralPath $item) -and ((Get-Item -LiteralPath $item -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'No se permiten enlaces/junctions.' }
    }
    return $full
}
function Assert-SDChild([string]$Path,[string]$Root) {
    $full=Assert-SDPath $Path; $parent=Assert-SDPath $Root
    if (-not $full.StartsWith($parent+'\',[StringComparison]::OrdinalIgnoreCase)) { throw 'El destino sale de la carpeta autorizada.' }
    return $full
}
function New-SDPrivateDirectory([string]$Path) {
    $full=Assert-SDPath $Path
    if((Test-Path -LiteralPath $full -PathType Container) -and (Get-Acl -LiteralPath $full).AreAccessRulesProtected) { return $full }
    [IO.Directory]::CreateDirectory($full) | Out-Null
    $acl=[Security.AccessControl.DirectorySecurity]::new(); $acl.SetAccessRuleProtection($true,$false)
    $owner=[Security.Principal.WindowsIdentity]::GetCurrent().User
    foreach($sid in @($owner,[Security.Principal.SecurityIdentifier]::new('S-1-5-18'),[Security.Principal.SecurityIdentifier]::new('S-1-5-32-544'))) {
        $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($sid,'FullControl','ContainerInherit,ObjectInherit','None','Allow'))
    }
    [IO.FileSystemAclExtensions]::SetAccessControl([IO.DirectoryInfo]::new($full),$acl)
    return $full
}
function Save-SDConfig([string]$Path,[hashtable]$Data) {
    $full=Assert-SDPath $Path
    if(Test-Path -LiteralPath $full) { throw 'La configuración ya existe; no se sobrescribirá.' }
    $null=New-SDPrivateDirectory ([IO.Path]::GetDirectoryName($full))
    $plain=[Text.Encoding]::UTF8.GetBytes(($Data | ConvertTo-Json -Depth 20 -Compress))
    try {
        $protected=[Security.Cryptography.ProtectedData]::Protect($plain,[Text.Encoding]::UTF8.GetBytes('SistemaDocumentos:external:v1'),[Security.Cryptography.DataProtectionScope]::LocalMachine)
        [IO.File]::WriteAllBytes($full,([Text.Encoding]::ASCII.GetBytes('SDCFG001')+$protected))
    } finally { [Array]::Clear($plain,0,$plain.Length) }
}
function Read-SDConfig([string]$Path) {
    $bytes=[IO.File]::ReadAllBytes((Assert-SDPath $Path))
    if($bytes.Length -le 8 -or $bytes.Length -gt 1MB -or [Text.Encoding]::ASCII.GetString($bytes,0,8) -ne 'SDCFG001') { throw 'Configuración protegida inválida.' }
    $plain=[Security.Cryptography.ProtectedData]::Unprotect($bytes[8..($bytes.Length-1)],[Text.Encoding]::UTF8.GetBytes('SistemaDocumentos:external:v1'),[Security.Cryptography.DataProtectionScope]::LocalMachine)
    try { return ([Text.Encoding]::UTF8.GetString($plain) | ConvertFrom-Json) }
    finally { [Array]::Clear($plain,0,$plain.Length) }
}
function Invoke-SDMySql($MySql,[string]$PrivateRoot,[string]$Database,[string]$Query='',[string]$InputFile='',[string]$DumpFile='') {
    if($Database -and $Database -notmatch '^[a-zA-Z0-9_]{1,64}$') { throw 'Nombre de BD inválido.' }
    $private=New-SDPrivateDirectory (Join-Path (Assert-SDPath $PrivateRoot) ('mysql_'+[Guid]::NewGuid().ToString('N')))
    $credential=Assert-SDChild (Join-Path $private 'client.cnf') $private
    function Option([string]$Value) { if($Value -match '[\r\n\x00]') { throw 'Valor de configuración inválido.' }; return '"'+$Value.Replace('\','\\').Replace('"','\"')+'"' }
    $contents="[client]`nhost=$(Option $MySql.Host)`nport=$($MySql.Port)`nuser=$(Option $MySql.User)`npassword=$(Option $MySql.Password)`ndefault-character-set=utf8mb4`n"
    $tls=$MySql.PSObject.Properties['SslMode']
    if (-not $tls -and $MySql -is [System.Collections.IDictionary] -and $MySql.Contains('SslMode')) {
        $tls=[pscustomobject]@{ Value=$MySql['SslMode'] }
    }
    if ($tls) {
        if ($tls.Value -notin @('REQUIRED','VERIFY_IDENTITY')) { throw 'Modo TLS MySQL no admitido.' }
        $contents+="ssl-mode=$($tls.Value)"+[Environment]::NewLine
        if ($tls.Value -eq 'VERIFY_IDENTITY') {
            $contents+="ssl-ca=$(Option (Assert-SDPath $MySql.SslCa))"+[Environment]::NewLine
        }
    }
    [IO.File]::WriteAllText($credential,$contents,[Text.UTF8Encoding]::new($false))
    $info=[Diagnostics.ProcessStartInfo]::new()
    $info.FileName=Join-Path (Assert-SDPath $MySql.BinDirectory) $(if($DumpFile){'mysqldump.exe'}else{'mysql.exe'})
    $info.UseShellExecute=$false; $info.CreateNoWindow=$true; $info.RedirectStandardOutput=$true; $info.RedirectStandardError=$true; $info.RedirectStandardInput=$true
    if ($tls) {
        $info.ArgumentList.Add('--defaults-file='+$credential)
        foreach ($arg in @('--protocol=TCP',('--host='+$MySql.Host),('--port='+$MySql.Port),('--user='+$MySql.User))) { $info.ArgumentList.Add($arg) }
    } else { $info.ArgumentList.Add('--defaults-extra-file='+$credential) }
    if($DumpFile) {
        foreach($arg in @('--single-transaction','--quick','--routines','--triggers','--events','--no-tablespaces','--set-gtid-purged=OFF','--skip-dump-date',('--result-file='+$DumpFile),$Database)) { $info.ArgumentList.Add($arg) }
    } else { foreach($arg in @('--batch','--skip-column-names')) { $info.ArgumentList.Add($arg) }; if($Database){$info.ArgumentList.Add($Database)} }
    $process=$null
    try {
        $process=[Diagnostics.Process]::Start($info)
        $output=$process.StandardOutput.ReadToEndAsync(); $errorOutput=$process.StandardError.ReadToEndAsync()
        if($InputFile) { $stream=[IO.File]::OpenRead((Assert-SDPath $InputFile)); try { $stream.CopyTo($process.StandardInput.BaseStream) } finally { $stream.Dispose() } }
        elseif($Query) { $process.StandardInput.Write($Query) }
        $process.StandardInput.Close()
        if(-not $process.WaitForExit(180000)) { $process.Kill(); throw 'MySQL excedió el timeout.' }
        $null=$errorOutput.GetAwaiter().GetResult()
        if($process.ExitCode -ne 0) { throw 'La herramienta MySQL falló; no se marca éxito.' }
        return $output.GetAwaiter().GetResult().Trim()
    } finally {
        if($process) { $process.Dispose() }
        Remove-Item -LiteralPath $credential -Force
        Remove-Item -LiteralPath (Assert-SDChild $private $PrivateRoot)
    }
}
function Copy-SDTree([string]$Source,[string]$Destination) {
    $sourceRoot=Assert-SDPath $Source; $targetRoot=Assert-SDPath $Destination
    if(-not (Test-Path -LiteralPath $sourceRoot -PathType Container) -or (Test-Path -LiteralPath $targetRoot)) { throw 'La copia necesita origen existente y destino nuevo.' }
    [IO.Directory]::CreateDirectory($targetRoot) | Out-Null
    foreach($entry in Get-ChildItem -LiteralPath $sourceRoot -Recurse -Force) {
        $null=Assert-SDPath $entry.FullName
        $target=Assert-SDChild (Join-Path $targetRoot ([IO.Path]::GetRelativePath($sourceRoot,$entry.FullName))) $targetRoot
        if($entry.PSIsContainer) { [IO.Directory]::CreateDirectory($target) | Out-Null }
        else { [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null; [IO.File]::Copy($entry.FullName,$target,$false) }
    }
}
function Get-SDFileManifest([string]$Root) {
    $full=Assert-SDPath $Root
    return @(Get-ChildItem -LiteralPath $full -Recurse -File -Force | ForEach-Object {
        $relative=[IO.Path]::GetRelativePath($full,$_.FullName).Replace('\','/')
        if($relative -ne 'manifest.json') { $null=Assert-SDChild $_.FullName $full; [pscustomobject]@{ path=$relative; bytes=$_.Length; sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() } }
    } | Sort-Object path)
}
function Test-SDBackup([string]$Path,[switch]$AllowStaged) {
    $full=Assert-SDPath $Path; $manifest=Get-Content -LiteralPath (Join-Path $full 'manifest.json') -Raw | ConvertFrom-Json
    if($manifest.schema -ne 1 -or $manifest.kind -ne 'SistemaDocumentosBackup' -or (-not $AllowStaged -and $manifest.status -ne 'Verified')) { throw 'Manifiesto no válido/verificado.' }
    foreach($file in $manifest.files) { $null=Assert-SDChild (Join-Path $full $file.path) $full }
    $actual=Get-SDFileManifest $full
    if(($actual | ConvertTo-Json -Depth 5 -Compress) -ne ($manifest.files | ConvertTo-Json -Depth 5 -Compress)) { throw 'La verificación de archivos, tamaños o SHA falló.' }
    if(-not (Test-Path -LiteralPath (Join-Path $full 'mysql.sql')) -or -not (Test-Path -LiteralPath (Join-Path $full 'Storage')) -or -not (Test-Path -LiteralPath (Join-Path $full 'DataProtection'))) { throw 'Respaldo incompleto.' }
    return $manifest
}
