[CmdletBinding()]
param([Parameter(Mandatory)][string]$BackupPath)
. "$PSScriptRoot/Common.ps1"
$manifest=Test-SDBackup $BackupPath
[pscustomobject]@{ status='Verified'; files=$manifest.files.Count; version=$manifest.version; utc=$manifest.utc } | ConvertTo-Json -Compress
