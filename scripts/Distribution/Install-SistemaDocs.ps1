#Requires -Version 7.4
[CmdletBinding()]
param(
    [ValidateSet('Install','Remove','VerifyPackage')][string]$Action = 'Install',
    [string]$Payload
)
. "$PSScriptRoot/Common.ps1"
. "$PSScriptRoot/Settings.ps1"

if ($Action -eq 'VerifyPackage') {
    Test-DistributionPackage (Assert-SDPath $Payload)
    return
}
. "$PSScriptRoot/ServiceLifecycle.ps1"
. "$PSScriptRoot/Deployment.ps1"
. "$PSScriptRoot/Wizard.ps1"

$dataRoot = Join-Path ([Environment]::GetFolderPath('CommonApplicationData')) 'SistemaDocs-Distribucion'
$releaseRoot = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'SistemaDocs/Releases'
$statePath = Join-Path $dataRoot 'Private/state.sdc'
$pending = Join-Path $dataRoot '.operation-pending'
$logPath = Join-Path $dataRoot 'setup.log'
$lock = $null
$phase = 'Permisos y registro'
$ProgressPreference = 'SilentlyContinue'
. "$PSScriptRoot/PrerequisiteAssets.ps1"
. "$PSScriptRoot/ManagedMySql.ps1"
. "$PSScriptRoot/LabCertificate.ps1"

function Write-DistributionStatus([string]$Message) {
    [IO.File]::AppendAllText($logPath, ('{0:O} {1}{2}' -f [DateTime]::UtcNow, $Message, [Environment]::NewLine))
}
function Show-DistributionMessage([string]$Message, [string]$Icon) {
    $null = [Windows.Forms.MessageBox]::Show($Message, 'SistemaDocs', 'OK', $Icon)
}
function Initialize-DistributionRoot {
    $null = Assert-SDPath $dataRoot
    $admins = [Security.Principal.SecurityIdentifier]::new('S-1-5-32-544')
    $system = [Security.Principal.SecurityIdentifier]::new('S-1-5-18')
    if (-not (Test-Path -LiteralPath $dataRoot)) {
        $acl = [Security.AccessControl.DirectorySecurity]::new()
        $acl.SetOwner($admins)
        $acl.SetAccessRuleProtection($true, $false)
        foreach ($sid in @($admins,$system)) {
            $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($sid,'FullControl','ContainerInherit,ObjectInherit','None','Allow'))
        }
        [IO.FileSystemAclExtensions]::CreateDirectory($acl, $dataRoot) | Out-Null
    }
    $observed = Get-Acl -LiteralPath $dataRoot
    if (-not $observed.AreAccessRulesProtected -or $observed.GetOwner([Security.Principal.SecurityIdentifier]) -ne $admins) {
        throw 'La carpeta de datos existente no pertenece al instalador.'
    }
    foreach ($rule in $observed.GetAccessRules($true,$true,[Security.Principal.SecurityIdentifier])) {
        $writes = [Security.AccessControl.FileSystemRights]'Write,Delete,DeleteSubdirectoriesAndFiles,ChangePermissions,TakeOwnership'
        if ($rule.AccessControlType -eq 'Allow' -and $rule.IdentityReference -notin @($admins,$system) -and ($rule.FileSystemRights -band $writes)) {
            throw 'La raíz de datos tiene permisos de escritura ajenos.'
        }
    }
    $null = Assert-SDPath $logPath
}
function Get-KnownRelease([string]$Id) {
    if ($Id -cnotmatch '^[0-9a-f]{24}$') { throw 'Identificador de versión administrada no válido.' }
    Assert-SDChild (Join-Path $releaseRoot $Id) $releaseRoot
}
function Get-KnownConfig([string]$Id) {
    if ($Id -cnotmatch '^[0-9a-f]{24}$') { throw 'Identificador de configuración no válido.' }
    Assert-SDChild (Join-Path $dataRoot "Private/$Id") $dataRoot
}

try {
    $principal = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator) -or
        [Runtime.InteropServices.RuntimeInformation]::OSArchitecture -ne 'X64') {
        throw 'Usa PowerShell x64 con elevación de administrador en Windows x64.'
    }
    Initialize-DistributionRoot
    $lock = [IO.File]::Open((Assert-SDPath (Join-Path $dataRoot '.installer.lock')), 'OpenOrCreate','ReadWrite','None')
    Write-DistributionStatus ("Controlador $Action iniciado")
    $state = if (Test-Path -LiteralPath $statePath) { Read-SDConfig $statePath } else { $null }
    if ($state -and $state.Schema -ne 1) { throw 'Estado de instalación incompatible.' }
    $recoveredRelease = ''
    if (Test-Path -LiteralPath $pending) {
        $phase = 'Recuperación de una operación interrumpida'
        $marker = [IO.File]::ReadAllText((Assert-SDPath $pending))
        if (-not $state -and $Action -eq 'Install' -and $marker -cmatch '^managed:([0-9a-f]{24})$') {
            $interrupted = $Matches[1]
            $configOld = Get-KnownConfig $interrupted
            $recoveredRelease = Get-KnownRelease $interrupted
            Remove-DistributionServices $recoveredRelease $configOld
            $retired = New-SDPrivateDirectory (Join-Path $dataRoot "Private/interrupted-$([guid]::NewGuid().ToString('N'))")
            if (Test-Path -LiteralPath $configOld) { [IO.Directory]::Move($configOld, (Join-Path $retired 'Config')) }
            foreach ($file in @('server.pfx','migrate.sdc','mysql-ca.pem')) {
                $old = Assert-SDPath (Join-Path $dataRoot "Private/$file")
                if (Test-Path -LiteralPath $old) { [IO.File]::Move($old, (Join-Path $retired $file)) }
            }
            Write-DistributionStatus 'Configuración previa archivada. El esquema previo se conserva; el reintento empleará otro esquema vacío.'
        } elseif (-not ($state -and $state.Installed -and $marker -cin @($state.Id,"managed:$($state.Id)"))) {
            throw 'Se requiere revisión del estado de la instalación o actualización interrumpida.'
        }
        Remove-Item -LiteralPath $pending -Force
    }
    if ($Action -eq 'Remove') {
        if (-not $state) { throw 'No se encontró una instalación gestionada.' }
        $phase = 'Desinstalación'
        Remove-DistributionServices (Get-KnownRelease $state.Id) (Get-KnownConfig $state.Id)
        Remove-DistributionLabTrust
        foreach ($directory in Get-ChildItem -LiteralPath (Assert-SDPath $releaseRoot) -Directory) {
            if ($directory.Name -cnotmatch '^(?:[0-9a-f]{24}|(?:staging|retired)-[0-9a-f]{32})$') { continue }
            $target = Assert-SDChild $directory.FullName $releaseRoot
            foreach ($entry in Get-ChildItem -LiteralPath $target -Recurse -Force) { $null = Assert-SDChild $entry.FullName $target }
            Remove-Item -LiteralPath $target -Recurse -Force
        }
        $state.Installed = $false
        Save-DistributionState ($state | ConvertTo-Json -Depth 12 | ConvertFrom-Json -AsHashtable)
        Write-DistributionStatus 'Desinstalado. Datos conservados.'
        exit 0
    }

    $phase = 'Verificación del paquete'
    foreach ($path in @($dataRoot,$releaseRoot,$PSScriptRoot)) {
        $null = Assert-SDPath $path
        if ([IO.DriveInfo]::new([IO.Path]::GetPathRoot($path)).AvailableFreeSpace -lt 3GB) {
            throw 'Se requieren al menos 3 GB libres en los volúmenes de instalación.'
        }
    }
    $package = Join-Path ([IO.Path]::GetDirectoryName((Assert-SDPath $Payload))) "payload-$([guid]::NewGuid().ToString('N'))"
    [IO.Compression.ZipFile]::ExtractToDirectory($Payload, $package)
    $phase = 'Navegador de renderizado'
    $browserRelease = if ($state) { Get-KnownRelease $state.Id } else { $recoveredRelease }
    Restore-DistributionBrowser $package $browserRelease
    $phase = 'Verificación del paquete'
    $packageInfo = Test-DistributionPackage $package
    $release = Get-KnownRelease $packageInfo.Id
    $config = Get-KnownConfig $packageInfo.Id
    $null = [IO.Directory]::CreateDirectory($releaseRoot)
    $fresh = $null -eq $state
    $previousRelease = if ($state) { Get-KnownRelease $state.Id } else { $null }
    $previousConfig = if ($state) { Get-KnownConfig $state.Id } else { $null }
    $switching = $state -and $state.Installed -and $state.Id -ne $packageInfo.Id
    $recoverOld = $false
    $ownCandidate = $false

    if ($fresh) {
        $phase = 'Configuración inicial'
        foreach ($component in $components) {
            if (Get-DistributionService $component $release $config) { throw 'El servicio ya está registrado.' }
        }
        $data = Get-DistributionInitialInput
        $managed = $data.Engine -eq 'MySQL dedicado de SistemaDocs'
        if ($data.Profile -eq 'Laboratorio local') {
            $phase = 'Certificado HTTPS de laboratorio'
            $lab = Initialize-DistributionLabCertificate
            $data.Pfx = $lab.Pfx
            $data.PfxPassword = $lab.Password
        }
        if ($managed) { Assert-DistributionInput $data -BeforeDatabase }
        else { Assert-DistributionInput $data }
    } else {
        $data = $state.Data
        $managed = $data.PSObject.Properties['Engine'] -and $data.Engine -eq 'MySQL dedicado de SistemaDocs'
        if ($data.PSObject.Properties['Profile'] -and $data.Profile -eq 'Laboratorio local') {
            $null = Initialize-DistributionLabCertificate
        }
        if ($state.Installed) {
            foreach ($component in $components) { $null = Get-DistributionService $component $previousRelease $previousConfig }
        } else {
            foreach ($component in $components) {
                if (Get-DistributionService $component $release $config) { throw 'El servicio sigue registrado.' }
            }
        }
        if ($switching -and -not $managed -and -not (Test-DistributionSupabase $data)) { $backupInput = Get-DistributionBackupInput }
    }

    $markerValue = if ($fresh -and $managed) { "managed:$($packageInfo.Id)" } else { $packageInfo.Id }
    $databaseService = if ($managed) { $mysqlServiceName } else { '' }
    [IO.File]::WriteAllText($pending,$markerValue)
    try {
        if ($managed) {
            $phase = 'Instalación y arranque de MySQL dedicado'
            $instance = Start-ManagedMySql
            if ($fresh) {
                $phase = 'Creación de la base exclusiva'
                New-ManagedMySqlDatabase $instance $data
                Assert-DistributionInput $data
            } elseif ($switching) {
                $backupInput = @{BinDirectory=(Join-Path $instance.Binary 'bin'); User=$data.BackupUser; Password=$data.BackupPassword}
            }
        }
        $phase = 'Preparación de binarios'
        $valid = $false
        if (Test-Path -LiteralPath $release) {
            try { $valid = (Test-DistributionPackage $release).Id -ceq $packageInfo.Id } catch {}
        }
        if (-not $valid) {
            if ($state -and $state.Installed -and $state.Id -eq $packageInfo.Id) {
                Stop-DistributionServices $release $config
            }
            Repair-DistributionPackage $release $package
        }
        if ($fresh) {
            $phase = 'Migración y administrador inicial'
            Invoke-DistributionFresh $data $release $packageInfo.Browser $config
            if ($managed) { Disable-ManagedMigrationAccount $instance $data }
            $retained = @{}
            foreach ($key in @('Mode','Profile','Engine','Institution','WebUrl','ApiUrl','Bind','PfxPassword','DbHost','DbPort','Database','RuntimeUser','RuntimePassword','BackupUser','BackupPassword')) {
                if ($data.ContainsKey($key)) { $retained[$key] = $data[$key] }
            }
            $data = $retained
        } else {
            $phase = 'Comprobación del esquema existente'
            if (-not (Test-Path -LiteralPath $config)) { $null = Initialize-DistributionConfig $data $release $packageInfo.Browser $config }
            Invoke-DistributionApi $release (Join-Path $config 'Api.sdc') @('--sd-check-schema')
            if ($switching) {
                $recoverOld = $true
                $phase = 'Respaldo verificado antes de actualizar'
                Stop-DistributionServices $previousRelease $previousConfig
                if (Test-DistributionSupabase $data) { Backup-DistributionFiles $state.Id }
                else { Backup-Distribution $data $previousRelease $state.Id $backupInput }
                Remove-DistributionServices $previousRelease $previousConfig
            }
        }

        $phase = 'Arranque y verificación HTTPS'
        $ownCandidate = $true
        Start-DistributionServices $release $config $databaseService
        Test-DistributionHealth $data
        $phase = 'Registro de la versión activa'
        Save-DistributionState @{Schema=1; Id=$packageInfo.Id; Installed=$true; Data=$data}
        $ownCandidate = $false
        $recoverOld = $false
        Remove-Item -LiteralPath $pending -Force
        Write-DistributionStatus "Activo $($packageInfo.Id) modalidad $($data.Mode)"
        exit 0
    } catch {
        if ($ownCandidate -and ($fresh -or $switching -or -not $state.Installed)) {
            Remove-DistributionServices $release $config
        }
        if ($recoverOld) {
            Start-DistributionServices $previousRelease $previousConfig $databaseService
            Test-DistributionHealth $data
            Write-DistributionStatus 'Versión anterior recuperada'
        }
        if (-not $fresh) { Remove-Item -LiteralPath $pending -Force }
        throw
    }
} catch {
    $detail = $_.Exception.Message
    $explicit = $_.FullyQualifiedErrorId.StartsWith($detail, [StringComparison]::Ordinal) -and $detail -match '^[^\r\n]{1,220}$' -and
        $detail -match '^(?:La |El |Los |No |Revisa|Indica|Se |Faltan|Falta|Firma |Windows |Ya |Hay |PowerShell |Código |Tiempo |Comando |Usa )'
    try {
        $position = $_.InvocationInfo
        if ($lock) {
            $scriptName = if ($position.ScriptName) { Split-Path -Leaf $position.ScriptName } else { 'controlador' }
            Write-DistributionStatus ("Fallo en {0} [{1}; {2}, línea {3}]" -f $phase, $_.Exception.GetType().Name, $scriptName, $position.ScriptLineNumber)
            if ($explicit) { Write-DistributionStatus $detail }
        }
    } catch {}
    $hint = if ($explicit) { "`r`n$detail" } else { '' }
    Show-DistributionMessage "No se completó «$phase».$hint`r`nRegistro: $logPath" 'Error'
    exit 1
} finally { if ($lock) { $lock.Dispose() } }

