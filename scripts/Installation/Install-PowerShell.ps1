[CmdletBinding()]
param([Parameter(Mandatory)][string]$Destination)
. "$PSScriptRoot/../Operations/Common.ps1"
if(Test-Path -LiteralPath $Destination) { throw 'Destino nuevo obligatorio.' }
$null=New-SDPrivateDirectory $Destination
$version='7.6.5'
$hash='32EB8F6CDCE08F86E987D625A2733E54AC3E289AE7E1621B14C0B5BCEC2434EA'
$zip=Join-Path $Destination 'download.zip'
Invoke-WebRequest "https://github.com/PowerShell/PowerShell/releases/download/v$version/PowerShell-$version-win-x64.zip" -OutFile $zip -TimeoutSec 180
if((Get-FileHash -LiteralPath $zip).Hash -ne $hash) { throw 'SHA de PowerShell distinto de la publicación oficial.' }
Expand-Archive -LiteralPath $zip -DestinationPath $Destination
Remove-Item -LiteralPath (Assert-SDChild $zip $Destination)
& (Join-Path $Destination 'pwsh.exe') -NoProfile -Command '$PSVersionTable.PSVersion.ToString()'
if($LASTEXITCODE -ne 0) { throw 'PowerShell portable no funciona.' }
