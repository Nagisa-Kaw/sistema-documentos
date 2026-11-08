[CmdletBinding()]
param([Parameter(Mandatory)][string]$PackageRoot,[Parameter(Mandatory)][string]$ConfigPath,[ValidateSet('Api','Web')][string]$Component='Api',[switch]$CheckReadiness)
. "$PSScriptRoot/../Operations/Common.ps1"
$package=Assert-SDPath $PackageRoot
$config=Read-SDConfig $ConfigPath
if(-not $config.PSObject.Properties['settings'] -or -not $config.settings){throw 'La configuración requiere el objeto settings usado por API/Web.'}
$settings=$config.settings
$allValues=@($settings.PSObject.Properties|ForEach-Object {[string]$_.Value})
if($allValues|Where-Object {$_ -match 'SET_|example\.invalid|<[^>]+>'}){throw 'La configuración contiene marcadores sin resolver.'}
if(-not $settings.AllowedHosts -or $settings.AllowedHosts.Contains('*')){throw 'AllowedHosts requiere nombres exactos.'}
foreach($key in @('DataProtection:KeysPath','Operations:LogDirectory')){
 $value=[string]$settings.$key;$resolved=Assert-SDPath $value
 if(-not(Test-Path -LiteralPath $resolved -PathType Container) -or $resolved.StartsWith($package+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Las rutas persistentes deben existir fuera del paquete.'}
}
$endpoint=[string]$settings.'Kestrel:Endpoints:Https:Url';$uri=$null
if(-not[Uri]::TryCreate($endpoint,[UriKind]::Absolute,[ref]$uri) -or $uri.Scheme -ne 'https' -or $uri.UserInfo -or $uri.Query -or $uri.Fragment){throw 'Se requiere un endpoint HTTPS concreto sin credenciales.'}
if($Component -eq 'Api'){
 $builder=[System.Data.Common.DbConnectionStringBuilder]::new();$builder.ConnectionString=[string]$settings.'ConnectionStrings:DefaultConnection'
 if(-not $builder.ContainsKey('Database') -or [string]$builder['Database'] -notmatch '^sistemadocs_preprod_[a-z0-9_]+$'){throw 'Preproducción requiere su base independiente identificada; bases protegidas denegadas.'}
 if([string]$settings.'Plantillas:AllowIntegrationUserFallback' -ne 'false'){throw 'El fallback técnico debe estar deshabilitado.'}
 if(-not(Test-Path -LiteralPath (Assert-SDPath ([string]$settings.'Rendering:ExecutablePath')) -PathType Leaf)){throw 'Falta el ejecutable oficial verificado de Chromium.'}
 $storage=Assert-SDPath ([string]$settings.'Storage:RootPath');$keys=Assert-SDPath ([string]$settings.'DataProtection:KeysPath')
 if($storage -eq $keys -or $storage.StartsWith($keys+'\',[StringComparison]::OrdinalIgnoreCase) -or $keys.StartsWith($storage+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Storage y claves requieren directorios separados.'}
 if(-not(Test-Path -LiteralPath $storage -PathType Container) -or $storage.StartsWith($package+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Storage debe existir fuera del paquete.'}
}
$ready=$null;$webLive=$null;$dependencyReady=$null
if($CheckReadiness){
 if($Component -eq 'Api'){
  $response=Invoke-RestMethod -Uri ([Uri]::new($uri,'/health/ready')) -TimeoutSec 15
  if($response.status -ne 'Healthy'){throw 'Readiness API no saludable.'};$ready=$true
 }else{
  $response=Invoke-RestMethod -Uri ([Uri]::new($uri,'/health/live')) -TimeoutSec 15
  if($response.status -ne 'Healthy'){throw 'Liveness Web no saludable.'};$webLive=$true
  $apiUri=$null
  if(-not[Uri]::TryCreate([string]$settings.'Api:BaseUrl',[UriKind]::Absolute,[ref]$apiUri) -or $apiUri.Scheme -ne 'https' -or $apiUri.UserInfo -or $apiUri.Query -or $apiUri.Fragment){throw 'La dependencia API requiere HTTPS concreto sin credenciales.'}
  $response=Invoke-RestMethod -Uri ([Uri]::new($apiUri,'/health/ready')) -TimeoutSec 15
  if($response.status -ne 'Healthy'){throw 'Readiness de dependencia API no saludable.'};$dependencyReady=$true
 }
}
[pscustomobject]@{staticConfiguration='Verified';component=$Component;readiness=$ready;webLiveness=$webLive;apiDependencyReadiness=$dependencyReady;directSqlConnections=0;writes=0;publicationAuthorized=$false;scope='Configuración estática y TLS/salud opcional; Web no expone readiness propio. No acredita procesos, restore ni E2E.'}|ConvertTo-Json -Compress
