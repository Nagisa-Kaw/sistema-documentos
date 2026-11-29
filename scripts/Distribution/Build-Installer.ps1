#Requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory)][string]$CompilerPath,
    [string]$BrowserSource,
    [string]$PublishedPackage,
    [string]$PowerShellMsi,
    [ValidatePattern('^\d+\.\d+\.\d+(?:\.\d+)?$')][string]$Version = '1.0.1'
)
. "$PSScriptRoot/../Operations/Common.ps1"
. "$PSScriptRoot/Settings.ps1"
$out = Assert-SDPath $OutputDirectory
if (Test-Path -LiteralPath $out) { throw 'La compilación requiere un directorio nuevo.' }
$compiler = Assert-SDPath $CompilerPath
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) { throw 'Instala el compilador de Inno Setup y proporciona ISCC.exe.' }
$null = New-SDPrivateDirectory $out
$package = $PublishedPackage
if (-not $package) {
    $package = Join-Path $out 'runtime'
    $publish = @{ OutputDirectory = $package }
    if ($BrowserSource) { $publish.BrowserSource = $BrowserSource }
    & "$PSScriptRoot/../Installation/Publish-Windows.ps1" @publish | Out-Null
}
$package = Assert-SDPath $package
$manifest = Test-DistributionPackage $package

$buildRoot = New-SDPrivateDirectory (Join-Path $out 'build')
foreach ($file in @('Bootstrap.ps1','Prerequisites.json','PrerequisiteAssets.ps1','Install-SistemaDocs.ps1','Settings.ps1','Deployment.ps1','ServiceLifecycle.ps1','Wizard.ps1','ManagedMySql.ps1','LabCertificate.ps1')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $buildRoot
}
Copy-Item -LiteralPath "$PSScriptRoot/../Operations/Common.ps1" -Destination $buildRoot
# Windows PowerShell 5.1 needs a BOM to read Spanish text as UTF-8.
foreach ($file in @('Bootstrap.ps1','PrerequisiteAssets.ps1')) {
    $compatScript = Join-Path $buildRoot $file
    [IO.File]::WriteAllText($compatScript, [IO.File]::ReadAllText($compatScript), [Text.UTF8Encoding]::new($true))
}
$compilerArgs = @('/Qp', ("/O$out"), ("/DBuildRoot=$buildRoot"), ("/DAppBuildVersion=$Version"))
if ($PowerShellMsi) {
    $PowerShellMsi = Assert-SDPath $PowerShellMsi
    $pin = (Get-Content -LiteralPath (Join-Path $buildRoot 'Prerequisites.json') -Raw | ConvertFrom-Json).PowerShell
    $signature = Get-AuthenticodeSignature -LiteralPath $PowerShellMsi
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.GetNameInfo('SimpleName',$false) -notmatch $pin.Signer -or
        (Get-FileHash -LiteralPath $PowerShellMsi).Hash -ne $pin.Sha256) {
        throw 'El MSI de PowerShell no coincide con la firma y la huella oficiales fijadas para esta compilación.'
    }
    Copy-Item -LiteralPath $PowerShellMsi -Destination (Join-Path $buildRoot $pin.File)
    $licenseBase = 'https://raw.githubusercontent.com/PowerShell/PowerShell/v7.6.10'
    Invoke-WebRequest -Uri "$licenseBase/LICENSE.txt" -OutFile (Join-Path $buildRoot 'PowerShell-LICENSE.txt') -TimeoutSec 60
    Invoke-WebRequest -Uri "$licenseBase/ThirdPartyNotices.txt" -OutFile (Join-Path $buildRoot 'PowerShell-ThirdPartyNotices.txt') -TimeoutSec 60
    $compilerArgs += '/DOfflinePowerShell'
}
$browser = Get-Content -LiteralPath (Join-Path $package 'Browser/manifest.json') -Raw | ConvertFrom-Json
if ($browser.provider -ne 'ChromeForTesting' -or $browser.archiveSha256 -cnotmatch '^[0-9a-f]{64}$') {
    throw 'El instalador requiere el manifiesto de Chrome for Testing con hash del ZIP oficial.'
}
$zip = [IO.Compression.ZipFile]::Open((Join-Path $buildRoot 'payload.zip'), 'Create')
try {
    foreach ($file in Get-ChildItem -LiteralPath $package -File -Recurse -Force) {
        $relative = [IO.Path]::GetRelativePath($package, $file.FullName).Replace('\','/')
        if ($relative.StartsWith('Browser/') -and $relative -cne 'Browser/manifest.json') { continue }
        $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, $relative, 'Optimal')
    }
} finally { $zip.Dispose() }
& $compiler @compilerArgs "$PSScriptRoot/SistemaDocs.iss"
$installer = Join-Path $out "SistemaDocs-Servidor-$Version-win-x64.exe"
if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $installer)) { throw 'Inno Setup no produjo el instalador.' }
[pscustomobject]@{
    path = $installer
    bytes = (Get-Item -LiteralPath $installer).Length
    sha256 = (Get-FileHash -LiteralPath $installer).Hash.ToLowerInvariant()
    packageId = $manifest.Id
    sourceCommit = $manifest.Commit
    sourceDirty = $manifest.Dirty
    authentiCode = (Get-AuthenticodeSignature -LiteralPath $installer).Status.ToString()
    prerequisites = 'Official downloads, pinned SHA-256 and vendor Authenticode'
    powershellMsiEmbedded = [bool]$PowerShellMsi
    browserArchiveSha256 = $browser.archiveSha256
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $out 'installer-evidence.json') -Encoding UTF8

