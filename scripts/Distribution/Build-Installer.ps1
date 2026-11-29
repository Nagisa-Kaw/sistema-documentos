#Requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory)][string]$CompilerPath,
    [string]$BrowserSource,
    [string]$PublishedPackage,
    [ValidatePattern('^\d+\.\d+\.\d+(?:\.\d+)?$')][string]$Version = '1.0.0'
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
foreach ($file in @('Install-SistemaDocs.ps1','Settings.ps1','Deployment.ps1','ServiceLifecycle.ps1','Wizard.ps1')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $buildRoot
}
Copy-Item -LiteralPath "$PSScriptRoot/../Operations/Common.ps1" -Destination $buildRoot
[IO.Compression.ZipFile]::CreateFromDirectory($package, (Join-Path $buildRoot 'payload.zip'), 'Optimal', $false)
& $compiler '/Qp' ("/O$out") ("/DBuildRoot=$buildRoot") ("/DAppBuildVersion=$Version") "$PSScriptRoot/SistemaDocs.iss"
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
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $out 'installer-evidence.json') -Encoding UTF8

