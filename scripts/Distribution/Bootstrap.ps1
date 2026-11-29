# Windows PowerShell 5.1. Runs before the PowerShell 7 controller.
[CmdletBinding()]
param([switch]$LogOnly, [string]$PowerShellPath)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$root = Join-Path ([Environment]::GetFolderPath('CommonApplicationData')) 'SistemaDocs-Distribucion'
$log = Join-Path $root 'setup.log'
$step = 'Preparación del registro seguro'
$canLog = $false

function Write-Step([string]$Message) {
    [IO.File]::AppendAllText($log, ('{0:O} {1}{2}' -f [DateTime]::UtcNow, $Message, [Environment]::NewLine))
}

function Invoke-Prerequisite([string]$Component, [string]$Executable, [string]$Arguments) {
    $process = Start-Process -FilePath $Executable -ArgumentList $Arguments -WindowStyle Hidden -PassThru -Wait
    Write-Step "$Component devolvió $($process.ExitCode)."
    if ($process.ExitCode -in @(3010, 1641)) { exit 10 }
    if ($process.ExitCode -ne 0) { throw "Código de instalación $($process.ExitCode)." }
}

function Test-PowerShell {
    if (-not [IO.File]::Exists($PowerShellPath)) { return $false }
    $command = 'if ([Environment]::Is64BitProcess -and $PSVersionTable.PSVersion -ge [version]"7.4") { exit 0 }; exit 1'
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))
    $process = Start-Process -FilePath $PowerShellPath -ArgumentList "-NoLogo -NoProfile -NonInteractive -EncodedCommand $encoded" -WindowStyle Hidden -PassThru -Wait
    return $process.ExitCode -eq 0
}

function Test-VCRuntime {
    $registry = [Microsoft.Win32.RegistryKey]::OpenBaseKey('LocalMachine','Registry64')
    try {
        $entry = $registry.OpenSubKey('SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64')
        if (-not $entry) { return $false }
        try {
            return $entry.GetValue('Installed', 0) -eq 1 -and [version]($entry.GetValue('Version','v0.0').TrimStart('v')) -ge [version]'14.29.30139.0'
        } finally { $entry.Dispose() }
    } finally { $registry.Dispose() }
}

try {
    $admins = New-Object Security.Principal.SecurityIdentifier('S-1-5-32-544')
    $system = New-Object Security.Principal.SecurityIdentifier('S-1-5-18')
    $acl = New-Object Security.AccessControl.DirectorySecurity
    $acl.SetOwner($admins)
    $acl.SetAccessRuleProtection($true, $false)
    foreach ($sid in @($admins, $system)) {
        $acl.AddAccessRule((New-Object Security.AccessControl.FileSystemAccessRule($sid, 'FullControl', 'ContainerInherit,ObjectInherit', 'None', 'Allow')))
    }
    if (-not (Test-Path -LiteralPath $root)) { $null = [IO.Directory]::CreateDirectory($root, $acl) }
    if ((Get-Item -LiteralPath $root -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'La raíz es un enlace.' }
    $observed = Get-Acl -LiteralPath $root
    if (-not $observed.AreAccessRulesProtected -or $observed.GetOwner([Security.Principal.SecurityIdentifier]).Value -ne $admins.Value) {
        throw 'La raíz existente no pertenece al instalador.'
    }
    foreach ($rule in $observed.GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier])) {
        $writes = [Security.AccessControl.FileSystemRights]'Write,Delete,DeleteSubdirectoriesAndFiles,ChangePermissions,TakeOwnership'
        if ($rule.AccessControlType -eq 'Allow' -and $rule.IdentityReference.Value -notin @($admins.Value, $system.Value) -and ($rule.FileSystemRights -band $writes)) {
            throw 'La raíz tiene permisos de escritura ajenos.'
        }
    }
    if ((Test-Path -LiteralPath $log) -and ((Get-Item -LiteralPath $log -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'El registro es un enlace.'
    }
    $canLog = $true
    Write-Step 'Inicio del instalador elevado'
    if ($LogOnly) { exit 0 }

    . "$PSScriptRoot/PrerequisiteAssets.ps1"
    $assets = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Prerequisites.json') -Raw | ConvertFrom-Json
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $logAsset = { param($Message) Write-Step $Message }
    $step = 'PowerShell 7 x64'
    if (-not (Test-PowerShell)) {
        $msi = Get-VerifiedAsset 'PowerShell' $assets.PowerShell $PSScriptRoot $logAsset
        $msiLog = Join-Path $root "powershell-msi-$([guid]::NewGuid().ToString('N')).log"
        Invoke-Prerequisite $step "$env:SystemRoot\System32\msiexec.exe" ('/i "{0}" /qn /norestart /l*v "{1}" ADD_PATH=0' -f $msi, $msiLog)
        for ($attempt = 0; $attempt -lt 10 -and -not (Test-PowerShell); $attempt++) { Start-Sleep -Seconds 1 }
        if ($attempt -eq 10) { throw 'El MSI no dejó un PowerShell x64 ejecutable en la ruta esperada.' }
    }
    Write-Step 'PowerShell 7 x64 disponible'
    $step = 'Microsoft Visual C++ x64'
    if (-not (Test-VCRuntime)) {
        $exe = Get-VerifiedAsset 'Visual C++' $assets.VisualCpp $PSScriptRoot $logAsset
        $vcLog = Join-Path $root "visualcpp-$([guid]::NewGuid().ToString('N')).log"
        Invoke-Prerequisite $step $exe ('/install /quiet /norestart /log "{0}"' -f $vcLog)
        if (-not (Test-VCRuntime)) { throw 'Visual C++ x64 no quedó registrado.' }
    }
    Write-Step 'Microsoft Visual C++ x64 disponible'
    exit 0
} catch {
    if ($canLog) {
        Write-Step ("Fallo en {0}. Tipo {1}. HRESULT {2:X8}." -f $step, $_.Exception.GetType().Name, $_.Exception.HResult)
        if ($_.Exception.Message -match '^(?:No se pudo descargar|El SHA-256|La firma Authenticode|Código de instalación|El MSI no dejó|Visual C\+\+)') {
            Write-Step $_.Exception.Message
        }
    }
    switch ($step) {
        'PowerShell 7 x64' { exit 21 }
        'Microsoft Visual C++ x64' { exit 22 }
        default { exit 20 }
    }
}
