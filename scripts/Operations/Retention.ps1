[CmdletBinding(SupportsShouldProcess)]
param([Parameter(Mandatory)][string]$Root,[Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9_]{1,64}$')][string]$Database,[ValidateRange(1,365)][int]$Daily=7,[ValidateRange(1,52)][int]$Weekly=4,[ValidateRange(1,120)][int]$Monthly=3,[switch]$Apply)
. "$PSScriptRoot/Common.ps1"
$rootPath=Assert-SDPath $Root; $valid=@()
foreach($dir in Get-ChildItem -LiteralPath $rootPath -Directory -Filter 'backup_*') {
    if($dir.Name -notmatch '^backup_[0-9]{8}_[0-9]{6}_[a-f0-9]{8}$') { continue }
    try { $m=Test-SDBackup $dir.FullName; if($m.database -ne $Database) { continue }; $valid += [pscustomobject]@{ Path=$dir.FullName; Utc=[DateTime]::Parse($m.utc).ToUniversalTime() } } catch { continue }
}
$valid=@($valid | Sort-Object Utc -Descending); $keep=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
if($valid.Count) { $null=$keep.Add($valid[0].Path) }
foreach($group in @(
    @{ Count=$Daily; Key={ $_.Utc.ToString('yyyyMMdd') } },
    @{ Count=$Weekly; Key={ '{0}-{1}' -f [Globalization.ISOWeek]::GetYear($_.Utc),[Globalization.ISOWeek]::GetWeekOfYear($_.Utc) } },
    @{ Count=$Monthly; Key={ $_.Utc.ToString('yyyyMM') } }
)) {
    $representatives=@($valid | Group-Object -Property $group.Key | ForEach-Object { $_.Group | Sort-Object Utc -Descending | Select-Object -First 1 } | Sort-Object Utc -Descending | Select-Object -First $group.Count)
    foreach($item in $representatives) { $null=$keep.Add($item.Path) }
}
foreach($candidate in $valid | Where-Object { -not $keep.Contains($_.Path) }) {
    $safe=Assert-SDChild $candidate.Path $rootPath
    if($Apply -and $PSCmdlet.ShouldProcess($safe,'Eliminar backup antiguo verificado')) {
        $null=Test-SDBackup $safe
        Remove-Item -LiteralPath $safe -Recurse -Force
    }
    [pscustomobject]@{ candidate=$safe; applied=[bool]$Apply }
}
