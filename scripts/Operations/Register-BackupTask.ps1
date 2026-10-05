[CmdletBinding()]
param([Parameter(Mandatory)][string]$ConfigPath,[string]$TaskName='SistemaDocumentos-Backup',[ValidatePattern('^[0-2][0-9]:[0-5][0-9]$')][string]$At='02:00',[string]$PowerShellPath=(Join-Path $PSHOME 'pwsh.exe'),[datetime]$Once)
. "$PSScriptRoot/Common.ps1"
$null=Read-SDConfig $ConfigPath
if(Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue) { throw 'La tarea existe; no se sobrescribirá.' }
$script=Join-Path $PSScriptRoot 'Backup.ps1'; $arguments='-NoProfile -NonInteractive -File "'+$script+'" -ConfigPath "'+(Assert-SDPath $ConfigPath)+'"'
$action=New-ScheduledTaskAction -Execute (Assert-SDPath $PowerShellPath) -Argument $arguments
$trigger=if($Once){New-ScheduledTaskTrigger -Once -At $Once}else{New-ScheduledTaskTrigger -Daily -At $At}
$principal=New-ScheduledTaskPrincipal -UserId 'SYSTEM' -LogonType ServiceAccount -RunLevel Highest
$settings=New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Hours 1)
Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Description 'SQL + Storage + Data Protection; manifiesto verificado; pausa de servicios controlada.' | Out-Null
Write-Output 'Tarea registrada: sin sesión interactiva ni Visual Studio.'
