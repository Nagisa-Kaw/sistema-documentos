[CmdletBinding()]
param([Parameter(Mandatory)][string]$EvidenceRoot)
. "$PSScriptRoot/../../scripts/Operations/Common.ps1"
$root=Join-Path (Assert-SDPath $EvidenceRoot) ('retention-fixtures-'+[Guid]::NewGuid().ToString('N'))
$null=New-SDPrivateDirectory $root
function Fixture([string]$Name,[string]$Database,[string]$Utc) {
    $dir=Join-Path $root $Name; [IO.Directory]::CreateDirectory($dir) | Out-Null
    [IO.Directory]::CreateDirectory((Join-Path $dir 'Storage')) | Out-Null
    [IO.Directory]::CreateDirectory((Join-Path $dir 'DataProtection')) | Out-Null
    [IO.File]::WriteAllText((Join-Path $dir 'mysql.sql'),'-- synthetic fixture only; no real data')
    [IO.File]::WriteAllText((Join-Path $dir 'DataProtection/key-fixture.xml'),'<synthetic/>')
    $m=@{schema=1;kind='SistemaDocumentosBackup';status='Verified';database=$Database;utc=$Utc;version='synthetic';protectionMode='DpapiMachine';files=@(Get-SDFileManifest $dir)}
    [IO.File]::WriteAllText((Join-Path $dir 'manifest.json'),($m | ConvertTo-Json -Depth 6)); return $dir
}
$old=Fixture 'backup_20261001_000000_00000001' 'qa_retention_a' '2026-10-01T00:00:00Z'
$latest=Fixture 'backup_20261005_000000_00000002' 'qa_retention_a' '2026-10-05T00:00:00Z'
$other=Fixture 'backup_20261001_000000_00000003' 'qa_retention_b' '2026-10-01T00:00:00Z'
$legacy=Join-Path $root 'pre-legacy'; [IO.Directory]::CreateDirectory($legacy) | Out-Null
$null=Test-SDBackup $latest
$preview=@(& "$PSScriptRoot/../../scripts/Operations/Retention.ps1" -Root $root -Database qa_retention_a -Daily 1 -Weekly 1 -Monthly 1)
if($preview.Count -ne 1 -or -not (Test-Path -LiteralPath $old)) { throw 'Retention preview incorrect.' }
& "$PSScriptRoot/../../scripts/Operations/Retention.ps1" -Root $root -Database qa_retention_a -Daily 1 -Weekly 1 -Monthly 1 -Apply | Out-Null
if((Test-Path -LiteralPath $old) -or -not (Test-Path -LiteralPath $latest) -or -not (Test-Path -LiteralPath $other) -or -not (Test-Path -LiteralPath $legacy)) { throw 'Retention isolation failed.' }
[IO.File]::AppendAllText((Join-Path $other 'mysql.sql'),'corruption')
$rejected=$false;try { $null=Test-SDBackup $other } catch { $rejected=$true }; if(-not $rejected) { throw 'Corrupt backup accepted.' }
$rejected=$false;try { $null=Assert-SDChild ([IO.Path]::Combine($root,'../outside')) $root } catch { $rejected=$true };if(-not $rejected) { throw 'Path traversal accepted.' }
$rejected=$false;try { $null=Assert-SDPath ([Environment]::GetFolderPath('UserProfile')) } catch { $rejected=$true };if(-not $rejected) { throw 'Broad path accepted.' }
$summary=@{previewNonDestructive=$true;retentionAppliedInSyntheticFixtureOnly=$true;separateDatabasesPreserved=$true;legacyPreserved=$true;corruptionRejected=$true;pathTraversalRejected=$true;broadRootRejected=$true}
[IO.File]::WriteAllText((Join-Path $EvidenceRoot 'operations-result.json'),($summary | ConvertTo-Json))
Write-Output 'Operations: retention/verification and path safeguards passed in synthetic isolated fixtures.'
