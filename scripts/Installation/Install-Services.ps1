[CmdletBinding()]
param([Parameter(Mandatory)][string]$PackageRoot,[Parameter(Mandatory)][string]$ApiConfig,[Parameter(Mandatory)][string]$WebConfig,[ValidatePattern('^[a-zA-Z][a-zA-Z0-9-]{1,45}$')][string]$Prefix='SistemaDocumentos',[string]$QaRootCertificate,[switch]$ConfigureExisting,[string[]]$AclBoundary=@())
. "$PSScriptRoot/../Operations/Common.ps1"
$principal=[Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
if(-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Registrar servicios requiere elevación del operador.' }
$package=Assert-SDPath $PackageRoot; $api=Read-SDConfig $ApiConfig; $web=Read-SDConfig $WebConfig
if($QaRootCertificate) { Import-Certificate -FilePath (Assert-SDPath $QaRootCertificate) -CertStoreLocation Cert:\LocalMachine\Root | Out-Null }
function GrantDirectory([string]$Path,[string]$Identity,[string]$Rights,[bool]$Inherit=$true) {
    $full=Assert-SDPath $Path; $acl=Get-Acl -LiteralPath $full
    $inheritance=if($Inherit){'ContainerInherit,ObjectInherit'}else{'None'}
    $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($Identity,$Rights,$inheritance,'None','Allow')); Set-Acl -LiteralPath $full -AclObject $acl
}
$boundaries=@($AclBoundary | ForEach-Object { Assert-SDPath $_ })
function GrantAncestorMetadata([string]$Path,[string]$Identity) {
    # Non-inherited traversal/attributes ONLY: no listing or reading sibling files.
    for($parent=[IO.Path]::GetDirectoryName((Assert-SDPath $Path)); $parent -and $parent -ne [IO.Path]::GetPathRoot($parent) -and $parent -ne [Environment]::GetFolderPath('UserProfile'); $parent=[IO.Path]::GetDirectoryName($parent)) {
        if($boundaries.Count -and -not @($boundaries | Where-Object { $parent -eq $_ -or $parent.StartsWith($_+'\',[StringComparison]::OrdinalIgnoreCase) }).Count) { break }
        GrantDirectory $parent $Identity 'Traverse,ReadAttributes' $false
    }
}
foreach($component in @(@{Name='Api';Config=$ApiConfig;Data=$api},@{Name='Web';Config=$WebConfig;Data=$web})) {
    $name=$Prefix+'.'+$component.Name; $identity='NT SERVICE\'+$name
    $directory=Join-Path $package $component.Name; $exe=Join-Path $directory ('SistemaDocumentos.'+$component.Name+'.exe')
    $binary='"'+$exe+'" --environment Production --contentRoot "'+$directory+'" --sd-config "'+(Assert-SDPath $component.Config)+'"'
    if(Get-Service -Name $name -ErrorAction SilentlyContinue) {
        $existing=Get-CimInstance Win32_Service -Filter "Name='$name'"
        if(-not $ConfigureExisting -or $existing.StartName -ne $identity -or $existing.PathName -ne $binary) { throw 'El servicio existe con otro contrato; no se sobrescribirá.' }
    } else { & sc.exe create $name binPath= $binary obj= $identity start= delayed-auto | Out-Null; if($LASTEXITCODE -ne 0) { throw 'No se creó el servicio.' } }
    & sc.exe sidtype $name unrestricted | Out-Null; if($LASTEXITCODE -ne 0) { throw 'No se configuró el SID del servicio.' }
    & sc.exe failure $name reset= 86400 actions= restart/5000/restart/15000/restart/60000 | Out-Null
    if($LASTEXITCODE -ne 0) { throw 'No se configuró la recuperación del servicio.' }
    GrantDirectory $package $identity 'ReadAndExecute'
    GrantAncestorMetadata $component.Config $identity
    GrantAncestorMetadata $directory $identity
    $parent=[IO.Path]::GetDirectoryName($component.Config); GrantDirectory $parent $identity 'ReadAndExecute' $false
    $acl=Get-Acl -LiteralPath $component.Config; $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($identity,'Read','Allow')); Set-Acl -LiteralPath $component.Config -AclObject $acl
    foreach($field in @('DataProtection:KeysPath','Operations:LogDirectory')) { GrantDirectory $component.Data.settings.$field $identity 'Modify' }
    foreach($field in @('DataProtection:KeysPath','Operations:LogDirectory','Storage:RootPath','Kestrel:Certificates:Default:Path')) { GrantAncestorMetadata $component.Data.settings.$field $identity }
    if($component.Name -eq 'Api') {
        GrantDirectory $component.Data.settings.'Storage:RootPath' $identity 'Modify'
        foreach($caField in @('Operations:MySqlCaPath','Operations:DatabaseCaPath')) {
            $databaseCa=$component.Data.settings.PSObject.Properties[$caField]
            if(-not $databaseCa) { continue }
            $ca=Assert-SDPath $databaseCa.Value
            GrantAncestorMetadata $ca $identity
            $caAcl=Get-Acl -LiteralPath $ca
            $caAcl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($identity,'Read','Allow'))
            Set-Acl -LiteralPath $ca -AclObject $caAcl
        }
        if(Test-Path -LiteralPath (Join-Path $package 'Browser')) { GrantDirectory (Join-Path $package 'Browser') $identity 'ReadAndExecute' }
    }
    $certificate=$component.Data.settings.'Kestrel:Certificates:Default:Path'
    GrantDirectory ([IO.Path]::GetDirectoryName($certificate)) $identity 'ReadAndExecute' $false
    $certAcl=Get-Acl -LiteralPath $certificate; $certAcl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($identity,'Read','Allow')); Set-Acl -LiteralPath $certificate -AclObject $certAcl
}
Write-Output 'Servicios con cuenta virtual, autoarranque y recuperación registrados; aún no se arrancan.'
