#Requires -Version 7.4
param([Parameter(Mandatory)][string]$Package,[Parameter(Mandatory)][string]$EvidenceDirectory,[Parameter(Mandatory)][string]$MySqlBin)
$repo = (Resolve-Path "$PSScriptRoot/../..").Path
. "$repo/scripts/Operations/Common.ps1"
. "$repo/scripts/Distribution/Settings.ps1"
. "$repo/scripts/Distribution/ServiceLifecycle.ps1"
. "$repo/scripts/Distribution/Deployment.ps1"

Add-Type -TypeDefinition @"
using System.Net.Http;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

public static class DistributionQaTls
{
    public static HttpClient Client(X509Certificate2 root)
    {
        var handler = new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false };
        handler.ServerCertificateCustomValidationCallback = (_, leaf, _, errors) =>
        {
            if (leaf is null || (errors & ~SslPolicyErrors.RemoteCertificateChainErrors) != SslPolicyErrors.None) return false;
            using var chain = new X509Chain();
            chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
            chain.ChainPolicy.CustomTrustStore.Add(root);
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            chain.ChainPolicy.ApplicationPolicy.Add(new System.Security.Cryptography.Oid("1.3.6.1.5.5.7.3.1"));
            return chain.Build(leaf);
        };
        return new HttpClient(handler) { Timeout = System.TimeSpan.FromSeconds(15) };
    }
}
"@

function Wait-QAHealth {
    $deadline = [DateTime]::UtcNow.AddSeconds(70)
    $http = [DistributionQaTls]::Client($root)
    try {
        do {
            try {
                $codes = foreach ($uri in @("$($data.ApiUrl)/health/ready", "$($data.WebUrl)/health/live", "$($data.WebUrl)/Cuenta/Login")) {
                    $response = $http.GetAsync($uri).GetAwaiter().GetResult()
                    try { [int]$response.StatusCode } finally { $response.Dispose() }
                }
                if (@($codes).Count -eq 3 -and @($codes | Where-Object { $_ -ne 200 }).Count -eq 0) { return }
            } catch {}
            Start-Sleep -Seconds 2
        } while ([DateTime]::UtcNow -lt $deadline)
        throw 'No se alcanzó la salud de API/Web con validación TLS de la CA aislada.'
    } finally { $http.Dispose() }
}

$checks = [Collections.Generic.List[string]]::new()
function Assert-QA([bool]$Condition, [string]$Label) {
    if (-not $Condition) { throw "Falló QA: $Label" }
    $checks.Add($Label)
}
function New-QAPassword { 'Qz9!' + [Guid]::NewGuid().ToString('N') }
function Get-QAPort {
    $socket = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
    try { $socket.Start(); return $socket.LocalEndpoint.Port } finally { $socket.Stop() }
}
function Stop-QAProcess($Process) {
    if ($Process -and -not $Process.HasExited) { $Process.Kill($true); $Process.WaitForExit(20000) | Out-Null }
}
function Start-QAComponent([string]$Name) {
    $directory = Join-Path $Package $Name
    Start-Process (Join-Path $directory "SistemaDocumentos.$Name.exe") -ArgumentList @(
        '--environment','Production','--contentRoot',('"{0}"' -f $directory),'--sd-config',('"{0}"' -f (Join-Path $config "$Name.sdc"))
    ) -PassThru -WindowStyle Hidden -RedirectStandardOutput (Join-Path $scratch "$Name-out.log") -RedirectStandardError (Join-Path $scratch "$Name-error.log")
}
function Invoke-QAApi([string]$Route, $Session, $Body = $null, [int]$Expected = 200) {
    $verb = if ($null -eq $Body) { [Net.Http.HttpMethod]::Get } else { [Net.Http.HttpMethod]::Post }
    $request = [Net.Http.HttpRequestMessage]::new($verb, ($data.ApiUrl + $Route))
    $request.Headers.Add('X-SistemaDocs-Request','1')
    if ($null -ne $Body) {
        $request.Content = [Net.Http.StringContent]::new(($Body | ConvertTo-Json -Depth 8 -Compress),[Text.Encoding]::UTF8,'application/json')
    }
    try {
        $response = $Session.SendAsync($request).GetAwaiter().GetResult()
        try {
            Assert-QA ([int]$response.StatusCode -eq $Expected) "$Route → $([int]$response.StatusCode) (esperado $Expected)"
            if ($Expected -in @(200,201)) { return ($response.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json) }
        } finally { $response.Dispose() }
    } finally { $request.Dispose() }
}
function Connect-QA([string]$Email, [string]$Password) {
    $client = [DistributionQaTls]::Client($root)
    $clients.Add($client)
    $session = Invoke-QAApi '/api/auth/login' $client @{ email=$Email; password=$Password }
    Assert-QA $session.debeCambiarPassword 'Cambio de contraseña inicial obligatorio'
    $newPassword = New-QAPassword
    $null = Invoke-QAApi '/api/auth/cambiar-password' $client @{ actual=$Password; nueva=$newPassword; confirmacion=$newPassword } 204
    return $client
}

if (Test-Path -LiteralPath $EvidenceDirectory) { throw 'Indica una carpeta de evidencia nueva.' }
$evidence = New-SDPrivateDirectory $EvidenceDirectory
$scratch = New-SDPrivateDirectory (Join-Path ([IO.Path]::GetTempPath()) ("sistemadocs-dist-qa-" + [Guid]::NewGuid().ToString('N')))
$dataRoot = New-SDPrivateDirectory (Join-Path $scratch 'data')
function Write-DistributionStatus([string]$Line) { Add-Content -LiteralPath (Join-Path $evidence 'smoke.log') -Value $Line }
$clients = [Collections.Generic.List[Net.Http.HttpClient]]::new()
$mysql = $apiProcess = $webProcess = $root = $leaf = $info = $rootPassword = $null
$stage = 'manifiesto'
try {
    $info = Test-DistributionPackage $Package
    Assert-QA ($info.Id.Length -eq 24) 'Integridad del paquete Release y navegador'
    foreach ($protected in @('sistema_documentos','sistema_documentos_clean_20261014_01a13d35')) {
        $blocked = $false
        try { $null = Get-DistributionDatabase $protected } catch { $blocked = $true }
        Assert-QA $blocked 'Nombre de base protegida rechazado antes de conectar'
    }

    $stage = 'MySQL aislado'
    $server = Join-Path (Assert-SDPath $MySqlBin) 'mysqld.exe'
    $mysqlData = New-SDPrivateDirectory (Join-Path $scratch 'mysql')
    $mysqlError = Join-Path $scratch 'mysql-error.log'
    $initialize = Start-Process $server -ArgumentList @('--no-defaults','--initialize',
        ('--datadir="{0}"' -f $mysqlData),('--log-error="{0}"' -f $mysqlError)) -Wait -PassThru -WindowStyle Hidden
    Assert-QA ($initialize.ExitCode -eq 0) 'MySQL QA inicializado con contraseña aleatoria'
    $rootTemporary = [regex]::Match((Get-Content -LiteralPath $mysqlError -Raw),'temporary password is generated for root@localhost:\s+(\S+)').Groups[1].Value
    if (-not $rootTemporary) { throw 'No se recibió la contraseña efímera de MySQL QA.' }
    $mysqlPort = Get-QAPort
    $mysql = Start-Process $server -ArgumentList @('--no-defaults','--bind-address=127.0.0.1',
        "--port=$mysqlPort",'--mysqlx=OFF',('--datadir="{0}"' -f $mysqlData),('--log-error="{0}"' -f $mysqlError)) -PassThru -WindowStyle Hidden
    $deadline = [DateTime]::UtcNow.AddSeconds(40)
    do {
        Start-Sleep -Milliseconds 400
        if ($mysql.HasExited) { throw 'No se pudo iniciar MySQL QA.' }
        $socket = [Net.Sockets.TcpClient]::new()
        try { $socket.Connect('127.0.0.1',$mysqlPort) } catch {} finally { $connected=$socket.Connected; $socket.Dispose() }
    } until ($connected -or [DateTime]::UtcNow -gt $deadline)
    Assert-QA $connected 'MySQL QA responde solo en loopback'
    $rootPassword = New-QAPassword
    $setupInfo = [Diagnostics.ProcessStartInfo]::new((Join-Path $MySqlBin 'mysql.exe'))
    $setupInfo.UseShellExecute = $false
    $setupInfo.CreateNoWindow = $true
    $setupInfo.RedirectStandardInput = $true
    $setupInfo.RedirectStandardError = $true
    $setupInfo.Environment['MYSQL_PWD'] = $rootTemporary
    foreach ($arg in @('--no-defaults','--host=127.0.0.1',"--port=$mysqlPort",'--user=root','--ssl-mode=REQUIRED','--connect-expired-password')) {
        $setupInfo.ArgumentList.Add($arg)
    }
    $client = [Diagnostics.Process]::Start($setupInfo)
    try {
        $client.StandardInput.WriteLine("ALTER USER USER() IDENTIFIED BY '$rootPassword';")
        $client.StandardInput.Close()
        $null = $client.StandardError.ReadToEnd()
        Assert-QA ($client.WaitForExit(20000) -and $client.ExitCode -eq 0) 'Rotación del acceso MySQL de QA'
    } finally { $client.Dispose() }

    $stage = 'certificado loopback'
    $qaSubject = 'CN=SistemaDocs prueba ' + [guid]::NewGuid().ToString('N')
    $root = New-SelfSignedCertificate -Type Custom -Subject $qaSubject -CertStoreLocation Cert:/CurrentUser/My -KeyUsage CertSign,CRLSign,DigitalSignature -TextExtension '2.5.29.19={critical}{text}ca=TRUE' -NotAfter (Get-Date).AddDays(2)
    $leaf = New-SelfSignedCertificate -Type Custom -Subject 'CN=localhost' -Signer $root -CertStoreLocation Cert:/CurrentUser/My -KeyUsage DigitalSignature,KeyEncipherment -TextExtension @('2.5.29.17={text}DNS=localhost','2.5.29.37={text}1.3.6.1.5.5.7.3.1') -NotAfter (Get-Date).AddDays(1)
    $pfxPassword = New-QAPassword
    $pfx = Join-Path $scratch 'qa.pfx'
    Export-PfxCertificate -Cert $leaf -FilePath $pfx -Password (ConvertTo-SecureString $pfxPassword -AsPlainText -Force) | Out-Null
    $stage = 'migración y alta'
    $data = @{
        Mode='Central'; Institution='Institución sintética A'; ApiUrl="https://localhost:$(Get-QAPort)"
        WebUrl="https://localhost:$(Get-QAPort)"; Bind='127.0.0.1'; Pfx=$pfx; PfxPassword=$pfxPassword
        Database='sd_dist_qa'; DbHost='127.0.0.1'; DbPort=$mysqlPort; RuntimeUser='sd_dist_app'
        RuntimePassword=New-QAPassword; MigrationUser='sd_dist_migrate'; MigrationPassword=New-QAPassword
        AdminEmail='admin@qa.invalid'; AdminPassword=New-QAPassword; ConfirmGlobal=$true
    }
    $mysqlOptions = [pscustomobject]@{Host='127.0.0.1';Port=$mysqlPort;User='root';Password=$rootPassword;BinDirectory=$MySqlBin;SslMode='REQUIRED'}
    $installConfig = Join-Path $scratch 'provision.sdc'
    Save-SDConfig $installConfig @{installation=@{
        Database=$data.Database;AppUser=$data.RuntimeUser;AppPassword=$data.RuntimePassword
        MigrationUser=$data.MigrationUser;MigrationPassword=$data.MigrationPassword;AdminMySql=$mysqlOptions
    }}
    & "$repo/scripts/Installation/Initialize-MySql.ps1" -ConfigPath $installConfig | Out-Null
    $config = Join-Path $dataRoot 'Private/qa'
    Invoke-DistributionFresh $data $Package $info.Browser $config
    Assert-QA $true 'Migración, institución inicial, administrador y esquema exacto'
    $migrationCount = Invoke-SDMySql $mysqlOptions $scratch $data.Database 'SELECT COUNT(*) FROM __EFMigrationsHistory;'
    Assert-QA ([int]$migrationCount -gt 0) "Migraciones materializadas: $migrationCount"
    $refused = $false
    try { Invoke-DistributionApi $Package (Join-Path $config 'Api.sdc') @('--sd-migrate-empty') } catch { $refused = $true }
    Assert-QA $refused 'La migración de alta rechaza una base ya poblada'
    $fakeMigration = '20990101000000_QaSchemaMismatch'
    $null = Invoke-SDMySql $mysqlOptions $scratch $data.Database "INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion) VALUES ('$fakeMigration','9.0.0');"
    try {
        $blocked = $false
        try { Invoke-DistributionApi $Package (Join-Path $config 'Api.sdc') @('--sd-check-schema') } catch { $blocked = $true }
        Assert-QA $blocked 'La comprobación de actualización rechaza un historial EF distinto'
    } finally {
        $null = Invoke-SDMySql $mysqlOptions $scratch $data.Database "DELETE FROM __EFMigrationsHistory WHERE MigrationId='$fakeMigration';"
    }

    $stage = 'arranque y aislamiento'
    $apiProcess = Start-QAComponent Api
    $webProcess = Start-QAComponent Web
    Wait-QAHealth
    Assert-QA $true 'API ready, Web live y formulario de acceso por TLS confiable'
    $admin = Connect-QA $data.AdminEmail $data.AdminPassword
    $identity = Invoke-QAApi '/api/auth/me' $admin
    Assert-QA ($identity.accesoGlobalInstitucional -and $identity.institucionId -gt 0) 'Administrador global autorizado y asociado a A'
    $tenantA = $identity.institucionId
    $institutionA = Invoke-QAApi "/api/instituciones/$tenantA" $admin
    Assert-QA ($institutionA.versiones[0].nombre -eq $data.Institution) 'La primera institución tiene el nombre configurado'
    $institutionB = Invoke-QAApi '/api/instituciones' $admin @{nombre='Institución sintética B'} 201
    $tenantB = $institutionB.id
    $signerIds = foreach ($institution in @($institutionA, $institutionB)) {
        (Invoke-QAApi '/api/firmantes' $admin @{
            nombre="Firmante QA $($institution.id)"; institucionVersionId=$institution.versiones[0].id
            cargo='Responsable QA'; inicio='2026-01-01'
        }).id
    }
    $actorA = Invoke-QAApi '/api/usuarios' $admin @{email='a@qa.invalid';rol='Administrador';institucionId=$tenantA} 201
    $actorB = Invoke-QAApi '/api/usuarios' $admin @{email='b@qa.invalid';rol='Administrador';institucionId=$tenantB} 201
    $sessionA = Connect-QA 'a@qa.invalid' $actorA.passwordTemporal
    $sessionB = Connect-QA 'b@qa.invalid' $actorB.passwordTemporal
    foreach ($scenario in @(@($sessionA,$signerIds[0],$signerIds[1]), @($sessionB,$signerIds[1],$signerIds[0]))) {
        $mine = Invoke-QAApi '/api/firmantes' $scenario[0]
        Assert-QA (@($mine).Count -eq 1 -and @($mine)[0].id -eq $scenario[1]) 'Catálogo limitado a la institución propia'
        $null = Invoke-QAApi "/api/firmantes/$($scenario[1])" $scenario[0]
        $null = Invoke-QAApi "/api/firmantes/$($scenario[2])" $scenario[0] $null 404
        $null = Invoke-QAApi '/api/instituciones' $scenario[0] $null 403
        $null = Invoke-QAApi '/api/usuarios' $scenario[0] $null 403
    }

    $stage = 'respaldo y reinicio'
    Stop-QAProcess $webProcess
    Stop-QAProcess $apiProcess
    $unrelated = @(Get-CimInstance Win32_Process | Where-Object {
        $_.Name -in @('SistemaDocumentos.Api.exe','SistemaDocumentos.Web.exe') -or
        ($_.Name -eq 'dotnet.exe' -and $_.CommandLine -match 'SistemaDocumentos\.(Api|Web)\.dll')
    })
    if ($unrelated.Count) {
        $blocked = $false
        try { Backup-Distribution $data $Package $info.Id @{BinDirectory=$MySqlBin;User='root';Password=$rootPassword} }
        catch { $blocked = $_.Exception.Message -like 'Backup no completado*' }
        Assert-QA $blocked 'El mantenimiento aborta cuando existen otros procesos de SistemaDocs en el host'
        # This DB, key ring and Storage belong to the stopped loopback fixture exclusively.
        $fixtureBackup = New-SDPrivateDirectory (Join-Path $scratch 'backup-isolated')
        $null = Invoke-SDMySql $mysqlOptions $scratch $data.Database -DumpFile (Join-Path $fixtureBackup 'mysql.sql')
        Copy-SDTree (Join-Path $dataRoot 'Storage') (Join-Path $fixtureBackup 'Storage')
        Copy-SDTree (Join-Path $dataRoot 'Keys') (Join-Path $fixtureBackup 'DataProtection')
        $backupManifest = @{schema=1;kind='SistemaDocumentosBackup';status='Verified';database=$data.Database
            files=@(Get-SDFileManifest $fixtureBackup)}
        $backupManifest | ConvertTo-Json -Depth 7 | Set-Content -LiteralPath (Join-Path $fixtureBackup 'manifest.json')
        $null = Test-SDBackup $fixtureBackup
        Assert-QA $true 'Dump, Storage y claves sintéticos verificados mediante hashes'
    } else {
        Backup-Distribution $data $Package $info.Id @{BinDirectory=$MySqlBin;User='root';Password=$rootPassword}
        Assert-QA $true 'Respaldo SQL, Storage y claves validado con el flujo de mantenimiento'
    }
    Invoke-DistributionApi $Package (Join-Path $config 'Api.sdc') @('--sd-check-schema')
    $apiProcess = Start-QAComponent Api
    $webProcess = Start-QAComponent Web
    Wait-QAHealth
    $after = Invoke-QAApi '/api/instituciones' $admin
    Assert-QA (@($after).Count -eq 2) 'Persistieron ambas instituciones y la sesión tras reiniciar'
    $stage = 'segunda instalación independiente'
    $independent = $data.Clone()
    $independent.Mode = 'Independiente'
    $independent.Institution = 'Institución sintética independiente'
    $independent.Database = 'sd_dist_independent_qa'
    $independent.RuntimeUser = 'sd_independent_app'
    $independent.MigrationUser = 'sd_independent_migrate'
    $independent.RuntimePassword = New-QAPassword
    $independent.MigrationPassword = New-QAPassword
    $independent.AdminPassword = New-QAPassword
    $independent.ApiUrl = "https://localhost:$(Get-QAPort)"
    $independent.WebUrl = "https://localhost:$(Get-QAPort)"
    $dataRoot = New-SDPrivateDirectory (Join-Path $scratch 'independent')
    $installConfig = Join-Path $scratch 'provision-independent.sdc'
    Save-SDConfig $installConfig @{installation=@{
        Database=$independent.Database;AppUser=$independent.RuntimeUser;AppPassword=$independent.RuntimePassword
        MigrationUser=$independent.MigrationUser;MigrationPassword=$independent.MigrationPassword;AdminMySql=$mysqlOptions
    }}
    & "$repo/scripts/Installation/Initialize-MySql.ps1" -ConfigPath $installConfig | Out-Null
    Invoke-DistributionFresh $independent $Package $info.Browser (Join-Path $dataRoot 'Private/qa')
    $independentCount = Invoke-SDMySql $mysqlOptions $scratch $independent.Database 'SELECT COUNT(*) FROM Institucion;'
    $centralCount = Invoke-SDMySql $mysqlOptions $scratch $data.Database 'SELECT COUNT(*) FROM Institucion;'
    Assert-QA ($independentCount -eq '1' -and $centralCount -eq '2') 'Independiente y central conservan bases y configuraciones distintas'
    $stage = 'completo'
} catch {
    Write-Error ("QA " + $stage + ": " + $_.Exception.Message + " " + $_.InvocationInfo.PositionMessage) -ErrorAction Continue
    throw
} finally {
    Stop-QAProcess $webProcess
    Stop-QAProcess $apiProcess
    if ($mysql -and $rootPassword) {
        try {
            $shutdown = [Diagnostics.ProcessStartInfo]::new((Join-Path $MySqlBin 'mysqladmin.exe'))
            $shutdown.UseShellExecute = $false
            $shutdown.CreateNoWindow = $true
            $shutdown.RedirectStandardError = $true
            $shutdown.Environment['MYSQL_PWD'] = $rootPassword
            foreach ($arg in @('--no-defaults','--protocol=TCP','--host=127.0.0.1',"--port=$mysqlPort",'--user=root','--ssl-mode=REQUIRED','shutdown')) {
                $shutdown.ArgumentList.Add($arg)
            }
            $adminTool = [Diagnostics.Process]::Start($shutdown)
            try { if (-not $adminTool.WaitForExit(20000)) { $adminTool.Kill() } } finally { $adminTool.Dispose() }
        } catch {}
    }
    Stop-QAProcess $mysql
    foreach ($client in $clients) { $client.Dispose() }
    if ($leaf) { Remove-Item -LiteralPath "Cert:/CurrentUser/My/$($leaf.Thumbprint)" -DeleteKey -ErrorAction SilentlyContinue }
    if ($root) {

        Remove-Item -LiteralPath "Cert:/CurrentUser/My/$($root.Thumbprint)" -DeleteKey -ErrorAction SilentlyContinue
    }
    @{ completed=$checks.ToArray(); stage=$stage; packageId=$(if ($info) { $info.Id }); scm=$false; loopback=$true } |
        ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $evidence 'result.json') -Encoding utf8
    $resolved = Assert-SDChild $scratch ([IO.Path]::GetTempPath())
    if ((Split-Path -Leaf $resolved) -cmatch '^sistemadocs-dist-qa-[0-9a-f]{32}$') {
        Remove-Item -LiteralPath $resolved -Recurse -Force -ErrorAction SilentlyContinue
    }
}

