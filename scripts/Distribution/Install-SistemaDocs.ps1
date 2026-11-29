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
$phase = 'Precondiciones'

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
        [IO.FileSystemAclExtensions]::CreateDirectory([IO.DirectoryInfo]::new($dataRoot), $acl) | Out-Null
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
    if (Test-Path -LiteralPath $pending) { throw 'Hay una operación interrumpida. Revisa el procedimiento de recuperación antes de continuar.' }
    $state = if (Test-Path -LiteralPath $statePath) { Read-SDConfig $statePath } else { $null }
    if ($state -and $state.Schema -ne 1) { throw 'Estado de instalación incompatible.' }
    if ($Action -eq 'Remove') {
        if (-not $state) { throw 'No se encontró una instalación gestionada.' }
        $phase = 'Desinstalación'
        Remove-DistributionServices (Get-KnownRelease $state.Id) (Get-KnownConfig $state.Id)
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
    foreach ($path in @($dataRoot,$releaseRoot)) {
        $null = Assert-SDPath $path
        if ([IO.DriveInfo]::new([IO.Path]::GetPathRoot($path)).AvailableFreeSpace -lt 3GB) {
            throw 'Se requieren al menos 3 GB libres en los volúmenes de instalación.'
        }
    }
    $package = Join-Path ([IO.Path]::GetDirectoryName((Assert-SDPath $Payload))) 'payload'
    [IO.Compression.ZipFile]::ExtractToDirectory($Payload, $package)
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
        Assert-DistributionInput $data
    } else {
        $data = $state.Data
        if ($state.Installed) {
            foreach ($component in $components) { $null = Get-DistributionService $component $previousRelease $previousConfig }
        } else {
            foreach ($component in $components) {
                if (Get-DistributionService $component $release $config) { throw 'El servicio sigue registrado.' }
            }
        }
        if ($switching) { $backupInput = Get-DistributionBackupInput }
    }

    [IO.File]::WriteAllText($pending,$packageInfo.Id)
    try {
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
            $data = $data | Select-Object Mode,Institution,WebUrl,ApiUrl,Bind,PfxPassword,DbHost,DbPort,Database,RuntimeUser,RuntimePassword
        } else {
            $phase = 'Comprobación del esquema existente'
            if (-not (Test-Path -LiteralPath $config)) { $null = Initialize-DistributionConfig $data $release $packageInfo.Browser $config }
            Invoke-DistributionApi $release (Join-Path $config 'Api.sdc') @('--sd-check-schema')
            if ($switching) {
                $recoverOld = $true
                $phase = 'Respaldo verificado antes de actualizar'
                Stop-DistributionServices $previousRelease $previousConfig
                Backup-Distribution $data $previousRelease $state.Id $backupInput
                Remove-DistributionServices $previousRelease $previousConfig
            }
        }

        $phase = 'Arranque y verificación HTTPS'
        $ownCandidate = $true
        Start-DistributionServices $release $config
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
            Start-DistributionServices $previousRelease $previousConfig
            Test-DistributionHealth $data
            Write-DistributionStatus 'Versión anterior recuperada'
        }
        if (-not $fresh) { Remove-Item -LiteralPath $pending -Force }
        throw
    }
} catch {
    if ($lock) { Write-DistributionStatus ("Bloqueado en " + $phase + ' [' + $_.Exception.GetType().Name + ']') }
    $hint = if (Test-Path -LiteralPath $pending) { ' Se conservó el marcador de recuperación.' } else { '' }
    Show-DistributionMessage "No se completó la operación en «$phase».$hint Consulta la guía de administración y el registro en $logPath." 'Error'
    exit 1
} finally { if ($lock) { $lock.Dispose() } }

