[CmdletBinding()]
param([Parameter(Mandatory)][string]$Path)
. "$PSScriptRoot/Common.ps1"
# Input may come from an operator/secret provider, never a command-line password or a file in the release.
if(-not $env:SISTEMADOCS_CONFIG_JSON) { throw 'Proporciona SISTEMADOCS_CONFIG_JSON mediante un proveedor externo; no se imprimirá.' }
try { Save-SDConfig $Path ($env:SISTEMADOCS_CONFIG_JSON | ConvertFrom-Json -AsHashtable) }
finally { Remove-Item Env:SISTEMADOCS_CONFIG_JSON -ErrorAction SilentlyContinue }
Write-Output 'Configuración externa cifrada creada.'
