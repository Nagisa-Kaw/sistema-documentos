$mysqlServiceName = 'SistemaDocs-MySQL'
$mysqlIdentity = "NT SERVICE\$mysqlServiceName"

function New-DistributionPassword {
    return 'Sd9!' + [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
}

function Invoke-DistributionProcess([string]$File, [string[]]$Arguments, [int]$Timeout = 240000) {
    $info = [Diagnostics.ProcessStartInfo]::new($File)
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    foreach ($argument in $Arguments) { $info.ArgumentList.Add($argument) }
    $process = [Diagnostics.Process]::Start($info)
    try {
        $out = $process.StandardOutput.ReadToEndAsync()
        $err = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit($Timeout)) {
            $process.Kill($true)
            throw "Tiempo de espera agotado al ejecutar $([IO.Path]::GetFileName($File))."
        }
        $null = $out.GetAwaiter().GetResult()
        $null = $err.GetAwaiter().GetResult()
        return $process.ExitCode
    } finally { $process.Dispose() }
}

function Grant-ManagedMySqlFolder([string]$Directory, [string]$Rights) {
    $acl = Get-Acl -LiteralPath (Assert-SDPath $Directory)
    $acl.SetAccessRule([Security.AccessControl.FileSystemAccessRule]::new($mysqlIdentity,$Rights,'ContainerInherit,ObjectInherit','None','Allow'))
    Set-Acl -LiteralPath $Directory -AclObject $acl
}

function Get-ManagedMySqlBinary([string]$Root, $Asset) {
    $folder = Assert-SDPath (Join-Path $Root "MySQL/$($Asset.File -replace '\.msi$')")
    $server = Join-Path $folder 'bin/mysqld.exe'
    if (-not (Test-Path -LiteralPath $server -PathType Leaf)) {
        if (Test-Path -LiteralPath $folder) { throw 'La carpeta binaria MySQL está incompleta.' }
        $msi = Get-VerifiedAsset 'MySQL Community x64' $Asset $PSScriptRoot { param($Message) Write-DistributionStatus $Message }
        $image = Join-Path $PSScriptRoot "mysql-image-$([guid]::NewGuid().ToString('N'))"
        $log = Join-Path $dataRoot "mysql-msi-$([guid]::NewGuid().ToString('N')).log"
        $code = Invoke-DistributionProcess "$env:SystemRoot\System32\msiexec.exe" @('/a',$msi,'/qn','/norestart','/l*v',$log,"TARGETDIR=$image")
        if ($code -ne 0) { throw "La extracción del MSI de MySQL devolvió $code." }
        $source = Assert-SDChild (Join-Path $image 'PFiles64/MySQL/MySQL Server 8.4') $image
        $staged = Assert-SDPath (Join-Path (Split-Path -Parent $folder) "staging-$([guid]::NewGuid().ToString('N'))")
        Copy-SDTree $source $staged
        [IO.Directory]::Move($staged, $folder)
    }
    foreach ($name in @('mysqld.exe','mysql.exe','mysqldump.exe')) {
        $signature = Get-AuthenticodeSignature -LiteralPath (Assert-SDPath (Join-Path $folder "bin/$name"))
        if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.GetNameInfo('SimpleName',$false) -notmatch $Asset.Signer) {
            throw "Firma de Oracle inválida en $name."
        }
    }
    return $folder
}

function Get-ManagedMySqlOptions($Instance, [string]$User, [string]$Password) {
    return [pscustomobject]@{
        Host='127.0.0.1'; Port=$Instance.Port; User=$User; Password=$Password
        BinDirectory=(Join-Path $Instance.Binary 'bin'); SslMode='REQUIRED'
    }
}

function Wait-ManagedMySql($Instance, [string]$Root) {
    $connection = Get-ManagedMySqlOptions $Instance 'root' $Instance.Password
    $deadline = [DateTime]::UtcNow.AddSeconds(75)
    do {
        try {
            if ((Invoke-SDMySql $connection $Root '' 'SELECT 1;') -eq '1') { return }
        } catch {}
        Start-Sleep -Seconds 2
    } while ([DateTime]::UtcNow -lt $deadline)
    throw 'El MySQL dedicado no respondió con TLS y las credenciales protegidas. Consulta el registro de MySQL.'
}

function Start-ManagedMySql {
    $root = Join-Path $dataRoot 'MySQL'
    $instancePath = Join-Path $root 'instance.sdc'
    $service = Get-CimInstance Win32_Service -Filter "Name='$mysqlServiceName'"
    $newInstance = -not (Test-Path -LiteralPath $instancePath -PathType Leaf)
    if ($newInstance) {
        if ($service -or (Test-Path -LiteralPath $root)) { throw 'Ya existe una instancia MySQL con ruta o servicio sin estado administrado.' }
        $assets = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Prerequisites.json') -Raw | ConvertFrom-Json
        $programRoot = Split-Path -Parent $releaseRoot
        $binary = Get-ManagedMySqlBinary $programRoot $assets.MySQL
        $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
        try {
            $listener.Start()
            $port = $listener.LocalEndpoint.Port
        } finally { $listener.Stop() }
        $stagedState = New-SDPrivateDirectory (Join-Path $dataRoot "mysql-staging-$([guid]::NewGuid().ToString('N'))")
        $instance = @{ Binary=$binary; Port=$port; Password=(New-DistributionPassword) }
        Save-SDConfig (Join-Path $stagedState 'instance.sdc') $instance
        [IO.Directory]::Move($stagedState, $root)
    } else {
        $instance = Read-SDConfig $instancePath
    }
    $instance = [pscustomobject]$instance
    $programRoot = Join-Path (Split-Path -Parent $releaseRoot) 'MySQL'
    $null = Assert-SDChild $instance.Binary $programRoot
    $server = Assert-SDPath (Join-Path $instance.Binary 'bin/mysqld.exe')
    $configRoot = Join-Path $root 'Service'
    $data = Join-Path $root 'Data'
    $config = Join-Path $configRoot 'my.ini'
    $initFile = Join-Path $configRoot 'first-start.sql'
    $ready = Join-Path $root 'initialized'
    $binaryPath = '"{0}" --defaults-file="{1}" {2}' -f $server, $config, $mysqlServiceName
    if ($service -and ($service.PathName -cne $binaryPath -or $service.StartName -ne $mysqlIdentity)) {
        throw 'El servicio MySQL existente tiene ruta o identidad ajena a esta instalación.'
    }
    $firstStart = -not (Test-Path -LiteralPath $ready)
    $settings = @"
[mysqld]
basedir="$($instance.Binary.Replace('\','/'))"
datadir="$($data.Replace('\','/'))"
bind-address=127.0.0.1
port=$($instance.Port)
mysqlx=OFF
require_secure_transport=ON
local_infile=OFF
partial_revokes=ON
skip-log-bin
log-error="$($data.Replace('\','/'))/mysql-error.log"
"@
    $sc = "$env:SystemRoot\System32\sc.exe"
    if ($firstStart) {
        $null = New-SDPrivateDirectory $configRoot
        try {
            if ($service) { Wait-ManagedMySql $instance $root }
        } catch {
            # No application schema exists before the initialized marker.
            Stop-Service $mysqlServiceName
            (Get-Service $mysqlServiceName).WaitForStatus('Stopped', [TimeSpan]::FromSeconds(30))
        }
        if (-not $service -or (Get-Service $mysqlServiceName).Status -eq 'Stopped') {
            if (Test-Path -LiteralPath $data) {
                $archive = Assert-SDChild (Join-Path $root "interrupted-$([guid]::NewGuid().ToString('N'))") $root
                [IO.Directory]::Move((Assert-SDChild $data $root), $archive)
            }
            $null = New-SDPrivateDirectory $data
            [IO.File]::WriteAllText($config, $settings)
            $code = Invoke-DistributionProcess $server @("--defaults-file=$config",'--initialize-insecure')
            if ($code -ne 0) { throw "La inicialización de MySQL devolvió $code." }
            [IO.File]::WriteAllText($initFile, "ALTER USER 'root'@'localhost' IDENTIFIED BY '$($instance.Password)';`n")
            [IO.File]::WriteAllText($config, "$settings`ninit-file=`"$($initFile.Replace('\','/'))`"`n")
            if (-not $service) {
                $code = Invoke-DistributionProcess $sc @('create',$mysqlServiceName,'binPath=',$binaryPath,'obj=',$mysqlIdentity,'start=','demand')
                if ($code -ne 0) { throw "Windows rechazó el registro del servicio MySQL (código $code)." }
            }
            Grant-ManagedMySqlFolder $configRoot 'ReadAndExecute'
            Grant-ManagedMySqlFolder $data 'Modify'
            try {
                Start-Service $mysqlServiceName
                Wait-ManagedMySql $instance $root
            } finally {
                [IO.File]::WriteAllText($config, $settings)
                Remove-Item -LiteralPath $initFile -Force
            }
        }
        [IO.File]::WriteAllText($config, $settings)
        if (Test-Path -LiteralPath $initFile) { Remove-Item -LiteralPath $initFile -Force }
        [IO.File]::WriteAllText($ready, '1')
    } else {
        if (-not $service) {
            if (-not (Test-Path -LiteralPath (Assert-SDChild $config $root) -PathType Leaf) -or
                -not (Test-Path -LiteralPath (Assert-SDChild $data $root) -PathType Container)) {
                throw 'Falta la configuración o el área de datos de la instancia MySQL existente.'
            }
            $code = Invoke-DistributionProcess $sc @('create',$mysqlServiceName,'binPath=',$binaryPath,'obj=',$mysqlIdentity,'start=','auto')
            if ($code -ne 0) { throw "Windows rechazó la reparación del servicio MySQL (código $code)." }
        }
        Start-Service $mysqlServiceName
        Wait-ManagedMySql $instance $root
    }
    $code = Invoke-DistributionProcess $sc @('config',$mysqlServiceName,'start=','auto')
    if ($code -ne 0) { throw 'No se pudo configurar el arranque automático de MySQL.' }
    Write-DistributionStatus 'MySQL dedicado disponible en loopback mediante TLS'
    return $instance
}

function New-ManagedMySqlDatabase($Instance, [hashtable]$Data) {
    $suffix = [guid]::NewGuid().ToString('N').Substring(0,16)
    $Data.DbHost = '127.0.0.1'
    $Data.DbPort = [string]$Instance.Port
    $Data.Database = "sd_$suffix"
    $Data.RuntimeUser = "sd_app_$suffix"
    $Data.RuntimePassword = New-DistributionPassword
    $Data.MigrationUser = "sd_mig_$suffix"
    $Data.MigrationPassword = New-DistributionPassword
    $Data.BackupUser = "sd_bak_$suffix"
    $Data.BackupPassword = New-DistributionPassword
    $schema = Get-DistributionDatabase $Data.Database
    $sql = @"
CREATE DATABASE $schema CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;
CREATE USER '$($Data.RuntimeUser)'@'127.0.0.1' IDENTIFIED BY '$($Data.RuntimePassword)' REQUIRE SSL;
CREATE USER '$($Data.MigrationUser)'@'127.0.0.1' IDENTIFIED BY '$($Data.MigrationPassword)' REQUIRE SSL;
CREATE USER '$($Data.BackupUser)'@'127.0.0.1' IDENTIFIED BY '$($Data.BackupPassword)' REQUIRE SSL;
GRANT SELECT, INSERT, UPDATE, DELETE ON $schema.* TO '$($Data.RuntimeUser)'@'127.0.0.1';
GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, ALTER, INDEX, DROP, REFERENCES ON $schema.* TO '$($Data.MigrationUser)'@'127.0.0.1';
GRANT SELECT, SHOW VIEW, EVENT, TRIGGER ON $schema.* TO '$($Data.BackupUser)'@'127.0.0.1';
GRANT SHOW_ROUTINE ON *.* TO '$($Data.BackupUser)'@'127.0.0.1';
"@
    $connection = Get-ManagedMySqlOptions $Instance 'root' $Instance.Password
    $null = Invoke-SDMySql $connection (Join-Path $dataRoot 'MySQL') '' $sql
}

function Disable-ManagedMigrationAccount($Instance, $Data) {
    $connection = Get-ManagedMySqlOptions $Instance 'root' $Instance.Password
    $null = Invoke-SDMySql $connection (Join-Path $dataRoot 'MySQL') '' "DROP USER '$($Data.MigrationUser)'@'127.0.0.1';"
}
