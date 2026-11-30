[CmdletBinding()]
param([ValidateSet('Enable','Remove')][string]$Action='Enable',[ValidateRange(1024,65535)][int[]]$Ports=@(7443,7444),[ValidatePattern('^[a-zA-Z][a-zA-Z0-9-]{1,45}$')][string]$Prefix='SistemaDocumentos-QA',[ValidateSet('Private','Public')][string]$Profile='Private',[string]$InterfaceAlias)
. "$PSScriptRoot/../Operations/Common.ps1"
if($Ports -contains 3306) { throw 'No se expone MySQL a la LAN.' }
if($Action -eq 'Enable' -and $Profile -eq 'Public' -and -not $InterfaceAlias) { throw 'En perfil Public se exige limitar la interfaz LAN explícitamente.' }
foreach($port in $Ports) {
    $name=$Prefix+'-HTTPS-'+$port
    if($Action -eq 'Remove') { Get-NetFirewallRule -Name $name -ErrorAction SilentlyContinue | Remove-NetFirewallRule; continue }
    if(Get-NetFirewallRule -Name $name -ErrorAction SilentlyContinue) { throw 'La regla ya existe; no se sobrescribirá.' }
    $options=@{Name=$name;DisplayName=$name;Direction='Inbound';Action='Allow';Protocol='TCP';LocalPort=$port;RemoteAddress='LocalSubnet';Profile=$Profile}
    if($InterfaceAlias) { $options.InterfaceAlias=$InterfaceAlias }
    New-NetFirewallRule @options | Out-Null
}
Write-Output 'Reglas limitadas a HTTPS/subred LAN; MySQL permanece sin regla de apertura.'
