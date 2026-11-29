$servicePrefix = 'SistemaDocumentos-Distribucion'
$components = @('Api','Web')

function Get-DistributionService([string]$Component, [string]$Release, [string]$ConfigRoot) {
    $name = "$servicePrefix.$Component"
    $service = Get-CimInstance Win32_Service -Filter "Name='$name'"
    if ($service) {
        $directory = Join-Path $Release $Component
        $exe = Join-Path $directory "SistemaDocumentos.$Component.exe"
        $config = Join-Path $ConfigRoot "$Component.sdc"
        $binary = '"{0}" --environment Production --contentRoot "{1}" --sd-config "{2}"' -f $exe, $directory, $config
        if ($service.PathName -cne $binary -or $service.StartName -ne "NT SERVICE\$name") {
            throw 'Ya existe un servicio con identidad o ruta ajena a esta instalación. Revisa el registro de Windows.'
        }
    }
    return $service
}

function Stop-DistributionServices([string]$Release, [string]$ConfigRoot) {
    foreach ($component in @('Web','Api')) {
        $service = Get-DistributionService $component $Release $ConfigRoot
        if ($service) {
            $controller = Get-Service $service.Name
            if ($controller.Status -ne 'Stopped') { Stop-Service $service.Name -ErrorAction Stop }
            $controller.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(45))
        }
    }
}

function Remove-DistributionServices([string]$Release, [string]$ConfigRoot) {
    foreach ($component in $components) { $null = Get-DistributionService $component $Release $ConfigRoot }
    Stop-DistributionServices $Release $ConfigRoot
    foreach ($component in @('Web','Api')) {
        $service = Get-DistributionService $component $Release $ConfigRoot
        if ($service) {
            & "$env:SystemRoot\System32\sc.exe" delete $service.Name | Out-Null
            if ($LASTEXITCODE -ne 0) { throw 'Windows no pudo quitar el servicio controlado.' }
            $deadline = [DateTime]::UtcNow.AddSeconds(20)
            while ((Get-CimInstance Win32_Service -Filter "Name='$($service.Name)'") -and [DateTime]::UtcNow -lt $deadline) {
                Start-Sleep -Milliseconds 300
            }
            if (Get-CimInstance Win32_Service -Filter "Name='$($service.Name)'") { throw 'El servicio sigue pendiente de eliminación. Cierra la consola de Servicios.' }
        }
    }
}

function Start-DistributionServices([string]$Release, [string]$ConfigRoot, [string]$DatabaseService) {
    foreach ($component in $components) { $null = Get-DistributionService $component $Release $ConfigRoot }
    $params = @{
        PackageRoot = $Release
        ApiConfig = Join-Path $ConfigRoot 'Api.sdc'
        WebConfig = Join-Path $ConfigRoot 'Web.sdc'
        Prefix = $servicePrefix
        AclBoundary = @($dataRoot, $releaseRoot)
        ConfigureExisting = $true
    }
    & (Join-Path $Release 'scripts/Installation/Install-Services.ps1') @params | Out-Null
    $sc = "$env:SystemRoot\System32\sc.exe"
    foreach ($component in $components) {
        $name = "$servicePrefix.$component"
        if ($DatabaseService) {
            $code = Invoke-DistributionProcess $sc @('config',$name,'depend=',$DatabaseService)
            if ($code -ne 0) { throw 'Windows no pudo vincular el servicio con MySQL dedicado.' }
        }
        Write-DistributionStatus "Iniciando servicio $name"
        $running = $false
        for ($attempt = 1; $attempt -le 3; $attempt++) {
            $service = Get-Service $name
            if ($service.Status -eq 'Stopped') {
                $code = Invoke-DistributionProcess $sc @('start',$name) 75000
                if ($code -notin @(0, 1053, 1056)) {
                    throw "Windows rechazó el inicio de $name (código $code)."
                }
                if ($code -eq 1053) {
                    Write-DistributionStatus "Windows devolvió 1053 al iniciar $name (intento $attempt)."
                    if ($attempt -lt 3) { Start-Sleep -Seconds 3 }
                    continue
                }
            }
            try {
                $service.WaitForStatus('Running', [TimeSpan]::FromSeconds(45))
                $running = $true
                break
            } catch {
                if ($_.Exception.InnerException -isnot [ServiceProcess.TimeoutException]) { throw }
                Write-DistributionStatus "$name todavía no está en ejecución (intento $attempt)."
            }
        }
        if (-not $running) { throw "El servicio $name no respondió a tiempo tras tres comprobaciones. Consulta el registro Sistema de Windows." }
        Write-DistributionStatus "Servicio $name en ejecución"
    }
}

function Test-DistributionHealth($Data) {
    $api = (Get-DistributionOrigin $Data.ApiUrl).GetLeftPart([UriPartial]::Authority)
    $web = (Get-DistributionOrigin $Data.WebUrl).GetLeftPart([UriPartial]::Authority)
    $deadline = [DateTime]::UtcNow.AddSeconds(75)
    do {
        try {
            $ready = Invoke-WebRequest "$api/health/ready" -TimeoutSec 5 -NoProxy
            $live = Invoke-WebRequest "$web/health/live" -TimeoutSec 5 -NoProxy
            $login = Invoke-WebRequest "$web/Cuenta/Login" -TimeoutSec 5 -NoProxy
            if ($ready.StatusCode -eq 200 -and $live.StatusCode -eq 200 -and $login.StatusCode -eq 200) { return }
        } catch {
            # Retry while Kestrel and the renderer start. Never log response bodies.
        }
        Start-Sleep -Seconds 2
    } while ([DateTime]::UtcNow -lt $deadline)
    throw 'Fallaron las comprobaciones HTTPS de API, Web o inicio de sesión.'
}

function Invoke-DistributionApi([string]$Release, [string]$Config, [string[]]$Flags, [hashtable]$Environment = @{}) {
    $api = Join-Path $Release 'Api'
    $exe = Join-Path $api 'SistemaDocumentos.Api.exe'
    $info = [Diagnostics.ProcessStartInfo]::new($exe)
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    foreach ($key in @($info.Environment.Keys)) {
        if ($key -match '^(ASPNETCORE_|DOTNET_|SISTEMADOCS_|ConnectionStrings__)') { $null = $info.Environment.Remove($key) }
    }
    foreach ($key in $Environment.Keys) { $info.Environment[$key] = $Environment[$key] }
    foreach ($arg in @('--environment','Production','--contentRoot',$api,'--sd-config',$Config) + $Flags) {
        $info.ArgumentList.Add($arg)
    }
    $process = [Diagnostics.Process]::Start($info)
    try {
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit(240000)) { $process.Kill($true); throw 'La operación de API excedió el tiempo permitido.' }
        $outcome = $stdout.GetAwaiter().GetResult()
        $errorText = $stderr.GetAwaiter().GetResult()
        if ($process.ExitCode -ne 0 -or $outcome -notmatch '"status":"(complete|created)"') {
            $errorType = [regex]::Match($errorText, 'Unhandled exception\.\s+([\w.]+)').Groups[1].Value
            $configurationKey = [regex]::Match($errorText, 'Configuración inválida o ausente: ([A-Za-z0-9: ()/.-]+)\. Consulta').Groups[1].Value
            $applicationFrame = [regex]::Match($errorText, ' at ((?:SistemaDocumentos|Microsoft.EntityFrameworkCore)[A-Za-z0-9.+_]+)\(').Groups[1].Value
            throw ("Comando de API $($Flags[0]) fallido. $errorType $configurationKey $applicationFrame".Trim())
        }
    } finally { $process.Dispose() }
}

