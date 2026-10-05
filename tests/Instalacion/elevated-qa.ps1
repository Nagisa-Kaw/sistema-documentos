[CmdletBinding()]
param([Parameter(Mandatory)][string]$EvidenceRoot,[ValidateSet('Install','Permissions','Restart','Schedule','ScheduleAgain','BackupMain','Status','Stop')][string]$Action)
$ErrorActionPreference='Stop'
$m=Get-Content -LiteralPath (Join-Path $EvidenceRoot 'installation-manifest.json') -Raw | ConvertFrom-Json
. (Join-Path $m.package 'scripts/Operations/Common.ps1')
$services=@('SistemaDocumentos-QA.Api','SistemaDocumentos-QA.Web')
$result=@{action=$Action;utc=[DateTime]::UtcNow.ToString('O');status='Failed'}
try {
 switch($Action) {
  Install {
   & (Join-Path $m.package 'scripts/Installation/Install-Services.ps1') -PackageRoot $m.package -ApiConfig $m.configs.serviceApi -WebConfig $m.configs.serviceWeb -Prefix SistemaDocumentos-QA -QaRootCertificate (Join-Path $m.certificate 'root-qa.cer')
   & (Join-Path $m.package 'scripts/Installation/Set-Firewall.ps1') -Profile Public -InterfaceAlias 'Wi-Fi'
   foreach($name in $services) { Start-Service $name; (Get-Service $name).WaitForStatus('Running',[TimeSpan]::FromSeconds(30)) }
  }
  Permissions {
   & (Join-Path $m.package 'scripts/Installation/Install-Services.ps1') -PackageRoot $m.package -ApiConfig $m.configs.serviceApi -WebConfig $m.configs.serviceWeb -Prefix SistemaDocumentos-QA -ConfigureExisting
   foreach($name in $services) { Start-Service $name; (Get-Service $name).WaitForStatus('Running',[TimeSpan]::FromSeconds(30)) }
  }
  Restart { foreach($name in @($services[1],$services[0])) { Stop-Service $name; (Get-Service $name).WaitForStatus('Stopped',[TimeSpan]::FromSeconds(45)) }; foreach($name in $services) { Start-Service $name; (Get-Service $name).WaitForStatus('Running',[TimeSpan]::FromSeconds(30)) } }
  Schedule {
   $source=Read-SDConfig $m.backupConfig
   $b=$source.backup; $b.Database=$m.database; $b.Storage=$m.storage; $b.Keys=$m.serviceKeys; $b.ProtectionMode='DpapiMachine'; $b.Services=$services
   $payload=@{backup=($b | ConvertTo-Json -Depth 10 | ConvertFrom-Json -AsHashtable)}
   $config=Join-Path $EvidenceRoot 'configuration/backup-scheduled.sdc'
   Save-SDConfig $config $payload
   $time=(Get-Date).AddMinutes(1)
   & (Join-Path $m.package 'scripts/Operations/Register-BackupTask.ps1') -ConfigPath $config -TaskName SistemaDocumentos-QA-Backup -PowerShellPath (Join-Path $EvidenceRoot 'prerequisites/PowerShell-7.6.5/pwsh.exe') -Once $time
   $result.scheduledUtc=$time.ToUniversalTime().ToString('O')
   & (Join-Path $m.package 'scripts/Operations/Register-BackupTask.ps1') -ConfigPath $config -TaskName SistemaDocumentos-QA-Backup-Diario -PowerShellPath (Join-Path $EvidenceRoot 'prerequisites/PowerShell-7.6.5/pwsh.exe')
   Disable-ScheduledTask -TaskName SistemaDocumentos-QA-Backup-Diario | Out-Null
   $result.daily='02:00, registered but disabled after QA to avoid confusing QA with production'
  }
  Stop { foreach($name in @($services[1],$services[0])) { Stop-Service $name } }
  ScheduleAgain {
   $time=(Get-Date).AddMinutes(1)
   Set-ScheduledTask -TaskName SistemaDocumentos-QA-Backup -Trigger (New-ScheduledTaskTrigger -Once -At $time) | Out-Null
   $result.scheduledUtc=$time.ToUniversalTime().ToString('O')
  }
  BackupMain {
   $source=Read-SDConfig $m.backupConfig; $source.backup.Services=$services
   $config=Join-Path $EvidenceRoot 'configuration/backup-main-controlled.sdc'
   Save-SDConfig $config @{backup=($source.backup | ConvertTo-Json -Depth 10 | ConvertFrom-Json -AsHashtable)}
   $backup=& (Join-Path $m.package 'scripts/Operations/Backup.ps1') -ConfigPath $config -SkipRetention
   $result.backup=$backup | ConvertFrom-Json
   $null=Test-SDBackup $result.backup.backup
  }
  Status {
   $info=Get-ScheduledTaskInfo -TaskName SistemaDocumentos-QA-Backup -ErrorAction SilentlyContinue
   if($info) { $result.task=@{lastRunUtc=$info.LastRunTime.ToUniversalTime().ToString('O');lastResult=$info.LastTaskResult} }
   $config=Read-SDConfig $m.backupConfig
   $candidate=Get-ChildItem -LiteralPath $config.backup.Root -Directory | Where-Object Name -match '^backup_[0-9]{8}_[0-9]{6}_[a-f0-9]{8}$' | Sort-Object Name -Descending | Select-Object -First 1
   if($candidate) { $verified=Test-SDBackup $candidate.FullName; $result.backup=@{path=$candidate.FullName;database=$verified.database;status=$verified.status;files=$verified.files.Count} }
  }
 }
 $result.status='Complete'
 $result.services=@(Get-Service -Name $services | Select-Object Name,Status,StartType)
 $result.mysql=(Get-Service MySQL80).Status.ToString()
} catch { $result.errorType=$_.Exception.GetType().Name; $result.location=$_.ScriptStackTrace; $result.error=$_.Exception.Message }
[IO.File]::WriteAllText((Join-Path $EvidenceRoot ('elevated-'+$Action.ToLowerInvariant()+'.json')),($result | ConvertTo-Json -Depth 10))
