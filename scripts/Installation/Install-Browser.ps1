[CmdletBinding()]
param([Parameter(Mandatory)][string]$ApiDirectory,[Parameter(Mandatory)][string]$Destination,[ValidateSet('Managed','ChromeForTesting')][string]$Provider='ChromeForTesting')
. "$PSScriptRoot/../Operations/Common.ps1"
$api=Assert-SDPath $ApiDirectory; $destinationRoot=Assert-SDPath $Destination
if(Test-Path -LiteralPath $destinationRoot) { throw 'Destino de browser nuevo obligatorio; no se modifica la caché existente.' }
$null=New-SDPrivateDirectory $destinationRoot
$registry=Get-Content -LiteralPath (Join-Path $api '.playwright/package/browsers.json') -Raw | ConvertFrom-Json
$pinned=($registry.browsers | Where-Object name -eq 'chromium').browserVersion
if($pinned -notmatch '^\d+\.\d+\.\d+\.\d+$') { throw 'Falta versión pinneada del paquete Playwright.' }
if($Provider -eq 'Managed') {
    $previous=$env:PLAYWRIGHT_BROWSERS_PATH; $env:PLAYWRIGHT_BROWSERS_PATH=$destinationRoot
    try { & (Join-Path $api 'playwright.ps1') install chromium --no-shell; if($LASTEXITCODE -ne 0) { throw 'No se instaló Chromium administrado.' } }
    finally { $env:PLAYWRIGHT_BROWSERS_PATH=$previous }
    $executable=(Get-ChildItem -LiteralPath $destinationRoot -Filter chrome.exe -File -Recurse | Select-Object -First 1).FullName
    $origin='Playwright CLI / browser registry'
} else {
    # Same Chromium major/build pinned by the exact Microsoft.Playwright package; no global browser install.
    $origin="https://storage.googleapis.com/chrome-for-testing-public/$pinned/win64/chrome-win64.zip"
    $archive=Join-Path $destinationRoot 'browser-download.zip'
    Invoke-WebRequest -Uri $origin -OutFile $archive -TimeoutSec 180
    $archiveHash=(Get-FileHash -LiteralPath $archive).Hash.ToLowerInvariant()
    Expand-Archive -LiteralPath $archive -DestinationPath $destinationRoot
    $executable=Join-Path $destinationRoot 'chrome-win64/chrome.exe'
    Remove-Item -LiteralPath (Assert-SDChild $archive $destinationRoot)
}
$null=Assert-SDChild $executable $destinationRoot
if(-not (Test-Path -LiteralPath $executable)) { throw 'Browser incompleto.' }
$manifest=@{ schema=1; provider=$Provider; browserVersion=$pinned; revision=($registry.browsers | Where-Object name -eq 'chromium').revision; source=$origin; executable=[IO.Path]::GetRelativePath($destinationRoot,$executable); sha256=(Get-FileHash -LiteralPath $executable).Hash.ToLowerInvariant(); files=@(Get-SDFileManifest $destinationRoot) }
if($Provider -eq 'ChromeForTesting') { $manifest.archiveSha256=$archiveHash }
[IO.File]::WriteAllText((Join-Path $destinationRoot 'manifest.json'),($manifest | ConvertTo-Json -Depth 6))
[pscustomobject]@{ provider=$Provider; version=$pinned; executable=$executable; pinned=$true } | ConvertTo-Json -Compress
