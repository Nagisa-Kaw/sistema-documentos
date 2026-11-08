[CmdletBinding()]
param([Parameter(Mandatory)][string]$PackageRoot,[Parameter(Mandatory)][string]$ConfigPath,[ValidateSet('Migrate','Bootstrap','AuthorizeGlobal')][string]$Operation,[switch]$ConfirmGlobalAccess)
. "$PSScriptRoot/../Operations/Common.ps1"
$api=Join-Path (Assert-SDPath $PackageRoot) 'Api'; $executable=Join-Path $api 'SistemaDocumentos.Api.exe'
$previous=$env:ASPNETCORE_ENVIRONMENT; $env:ASPNETCORE_ENVIRONMENT='Production'
try {
    if($Operation -eq 'Bootstrap' -and -not $env:SISTEMADOCS_BOOTSTRAP_PASSWORD) {
        $env:SISTEMADOCS_BOOTSTRAP_EMAIL=Read-Host 'Correo del primer Administrador'
        $secure=Read-Host 'Contraseña temporal (no se imprime)' -AsSecureString
        $env:SISTEMADOCS_BOOTSTRAP_PASSWORD=[Net.NetworkCredential]::new('',$secure).Password
    }
    if($Operation -eq 'AuthorizeGlobal' -and (-not $ConfirmGlobalAccess -or -not $env:SISTEMADOCS_GLOBAL_ADMIN_ID)){throw 'Indica la cuenta Administrador existente en SISTEMADOCS_GLOBAL_ADMIN_ID y confirma -ConfirmGlobalAccess.'}
    $flags=if($Operation -eq 'Migrate'){@('--sd-migrate')}elseif($Operation -eq 'Bootstrap'){@('--sd-bootstrap-admin')}else{@('--sd-authorize-global-admin','--confirm-global-access')}
    & $executable --contentRoot $api --sd-config (Assert-SDPath $ConfigPath) @flags
    if($LASTEXITCODE -ne 0) { throw 'Comando de instalación no completado.' }
} finally { $env:ASPNETCORE_ENVIRONMENT=$previous; Remove-Item Env:SISTEMADOCS_BOOTSTRAP_PASSWORD -ErrorAction SilentlyContinue; Remove-Item Env:SISTEMADOCS_BOOTSTRAP_EMAIL -ErrorAction SilentlyContinue }
