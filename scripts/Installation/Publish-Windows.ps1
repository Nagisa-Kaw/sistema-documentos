[CmdletBinding()]
param([Parameter(Mandatory)][string]$OutputDirectory,[switch]$SkipBrowser,[string]$BrowserSource)
. "$PSScriptRoot/../Operations/Common.ps1"
$repo=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..')); $target=Assert-SDPath $OutputDirectory
if(Test-Path -LiteralPath $target) { throw 'Publica en un directorio nuevo; no se borra ni sobrescribe un paquete anterior.' }
if($SkipBrowser -and $BrowserSource) { throw 'SkipBrowser y BrowserSource son opciones excluyentes.' }
if($BrowserSource) {
    $sourceBrowser=Assert-SDPath $BrowserSource
    if($target.StartsWith($sourceBrowser+'\',[StringComparison]::OrdinalIgnoreCase) -or $sourceBrowser.StartsWith($target+'\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Browser y publicación requieren destinos separados.' }
    $browserManifest=Get-Content -LiteralPath (Join-Path $sourceBrowser 'manifest.json') -Raw | ConvertFrom-Json
    if($browserManifest.schema -ne 1 -or $browserManifest.provider -notin @('Managed','ChromeForTesting')) { throw 'Manifiesto de browser no reconocido.' }
    $actual=@(Get-SDFileManifest $sourceBrowser); $expected=@($browserManifest.files | Sort-Object path)
    if($actual.Count -ne $expected.Count) { throw 'Browser reutilizable incompleto.' }
    for($i=0;$i -lt $actual.Count;$i++) {
        if($actual[$i].path -cne $expected[$i].path -or $actual[$i].bytes -ne $expected[$i].bytes -or $actual[$i].sha256 -cne $expected[$i].sha256) { throw 'Hash/tamaño del browser reutilizable inválido.' }
    }
    $sourceExecutable=Assert-SDChild (Join-Path $sourceBrowser $browserManifest.executable) $sourceBrowser
    if((Get-FileHash -LiteralPath $sourceExecutable).Hash.ToLowerInvariant() -cne $browserManifest.sha256) { throw 'Ejecutable del browser no verificado.' }
}
$null=New-SDPrivateDirectory $target
foreach($component in @(@{Name='Api';Project='backend/SistemaDocumentos.Api'},@{Name='Web';Project='web/SistemaDocumentos.Web'})) {
    & dotnet publish (Join-Path $repo $component.Project) -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o (Join-Path $target $component.Name)
    if($LASTEXITCODE -ne 0) { throw 'Publicación fallida; paquete no marcado completo.' }
}
Copy-SDTree (Join-Path $repo 'scripts') (Join-Path $target 'scripts')
if($BrowserSource) {
    $registry=Get-Content -LiteralPath (Join-Path $target 'Api/.playwright/package/browsers.json') -Raw | ConvertFrom-Json
    $pin=$registry.browsers | Where-Object name -eq 'chromium'
    if($browserManifest.browserVersion -ne $pin.browserVersion -or $browserManifest.revision -ne $pin.revision) { throw 'Browser reutilizable incompatible con Playwright publicado.' }
    Copy-SDTree $sourceBrowser (Join-Path $target 'Browser')
} elseif(-not $SkipBrowser) { & "$PSScriptRoot/Install-Browser.ps1" -ApiDirectory (Join-Path $target 'Api') -Destination (Join-Path $target 'Browser') | Out-Null }
$private=@(Get-ChildItem -LiteralPath $target -File -Recurse | Where-Object { $_.FullName -match '[\\/]App_Data[\\/]|secrets\.json$|\.(pfx|p12|sdc|sql)$' })
if($private.Count) { throw 'El paquete contiene un archivo privado; no se marca completo.' }
$commit=(& git -C $repo rev-parse HEAD).Trim(); $dirty=[bool](& git -C $repo status --porcelain)
$m=@{ schema=1; kind='SistemaDocumentosWindows'; utc=[DateTime]::UtcNow.ToString('O'); sourceCommit=$commit; sourceDirty=$dirty; platform='win-x64'; selfContained=$true; playwright='1.63.0'; windowsServices='10.0.12'; files=@(Get-SDFileManifest $target) }
[IO.File]::WriteAllText((Join-Path $target 'manifest.json'),($m | ConvertTo-Json -Depth 7))
[pscustomobject]@{ status='Published'; directory=$target; commit=$commit; sourceDirty=$dirty; selfContained=$true } | ConvertTo-Json -Compress
