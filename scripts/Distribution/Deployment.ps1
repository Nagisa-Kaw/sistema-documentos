function Assert-DistributionInput($Data, [switch]$BeforeDatabase) {
    $api = Get-DistributionOrigin $Data.ApiUrl
    $web = Get-DistributionOrigin $Data.WebUrl
    if ($api.Port -eq $web.Port) { throw 'API y Web deben usar puertos distintos en este servidor.' }
    $bindAddress = $null
    if ($Data.Bind -notmatch '^\d{1,3}(\.\d{1,3}){3}$' -or -not [Net.IPAddress]::TryParse($Data.Bind,[ref]$bindAddress)) {
        throw 'Indica una IPv4 de escucha válida.'
    }
    foreach ($port in @($api.Port, $web.Port)) {
        $socket = [Net.Sockets.TcpListener]::new($bindAddress, $port)
        try { $socket.ExclusiveAddressUse = $true; $socket.Start() }
        catch { throw 'Los puertos HTTPS deben estar disponibles en la dirección de escucha.' }
        finally { $socket.Stop() }
    }
    $supabase = Test-DistributionSupabase $Data
    $connectExisting = $supabase -and $Data['SupabaseMode'] -eq $supabaseConnect
    if ($Data.Mode -notin @('Independiente','Central')) { throw 'Revisa la modalidad.' }
    if (-not $connectExisting) {
        if ($Data.Institution.Trim().Length -notin (1..200) -or
            -not $Data.ConfirmGlobal -or $Data.AdminPassword -cne $Data.RepeatPassword -or $Data.AdminPassword.Length -lt 12) {
            throw 'Revisa modalidad, nombre, confirmación del acceso global y coincidencia de contraseña (mínimo 12 caracteres).'
        }
        if ($Data.AdminEmail -notmatch '^[^\s@]+@[^\s@]+\.[^\s@]+$' -or $Data.AdminEmail.Length -gt 254) { throw 'Indica un correo válido.' }
        if ($Data.AdminPassword -cnotmatch '[a-z]' -or $Data.AdminPassword -cnotmatch '[A-Z]' -or
            $Data.AdminPassword -notmatch '[0-9]' -or $Data.AdminPassword -notmatch '[^A-Za-z0-9]') {
            throw 'La contraseña temporal debe incluir mayúscula, minúscula, número y símbolo.'
        }
    }
    if ($BeforeDatabase) {
        Assert-DistributionCertificate $Data.Pfx $Data.PfxPassword @($api,$web) -Lab:($Data.Profile -eq 'Laboratorio local')
        return
    }
    if ($supabase) {
        $null = Get-DistributionDatabase $Data.Database -Supabase
        if ($Data.DbHost -notmatch '^[a-zA-Z0-9][a-zA-Z0-9.-]{0,252}$' -or $Data.DbPort -notmatch '^[0-9]{1,5}$' -or
            [int]$Data.DbPort -lt 1 -or [int]$Data.DbPort -gt 65535 -or $Data.RuntimeUser -notmatch '^[A-Za-z0-9_.-]{1,63}$' -or
            [string]::IsNullOrWhiteSpace($Data.RuntimePassword)) {
            throw 'Revisa la URI de Supabase y la contraseña de la base.'
        }
        $caFile = Assert-SDPath $Data.SupabaseCa
        if (-not (Test-Path -LiteralPath $caFile -PathType Leaf)) {
            throw 'No se encontró el certificado de Supabase. Descárgalo en Project Settings > Database > SSL Configuration.'
        }
        try { $caCertificate = [Security.Cryptography.X509Certificates.X509Certificate2]::new($caFile); $caCertificate.Dispose() }
        catch { throw 'El certificado de Supabase no es válido. Descárgalo de nuevo desde Supabase.' }
    } else {
    $null = Get-DistributionDatabase $Data.Database
    if ($Data.DbHost -notmatch '^[a-zA-Z0-9][a-zA-Z0-9.-]{0,252}$' -or $Data.DbPort -notmatch '^[0-9]{1,5}$' -or
        [int]$Data.DbPort -lt 1 -or [int]$Data.DbPort -gt 65535 -or $Data.RuntimeUser -notmatch '^sd_[a-z0-9_]{1,29}$' -or
        $Data.MigrationUser -notmatch '^sd_[a-z0-9_]{1,29}$' -or $Data.RuntimeUser -eq $Data.MigrationUser -or
        [string]::IsNullOrWhiteSpace($Data.RuntimePassword) -or [string]::IsNullOrWhiteSpace($Data.MigrationPassword)) {
        throw 'Revisa el origen y las dos cuentas dedicadas de MySQL.'
    }
    if ($Data.DbHost -ne '127.0.0.1' -and -not (Test-Path -LiteralPath (Assert-SDPath $Data.MySqlCa) -PathType Leaf)) {
        throw 'MySQL remoto requiere el archivo de CA en PEM.'
    }
    }
    $fonts = [Environment]::GetFolderPath('Fonts')
    foreach ($font in @('arial.ttf','arialbd.ttf','ariali.ttf','arialbi.ttf','times.ttf','timesbd.ttf','timesi.ttf','timesbi.ttf')) {
        if (-not (Test-Path -LiteralPath (Join-Path $fonts $font) -PathType Leaf)) {
            throw 'Instala las familias Arial y Times New Roman y sus estilos antes de continuar.'
        }
    }
    Assert-DistributionCertificate $Data.Pfx $Data.PfxPassword @($api,$web) -Lab:($Data -is [hashtable] -and $Data['Profile'] -eq 'Laboratorio local')
}

function Initialize-DistributionConfig($Data, [string]$Release, [string]$Browser, [string]$Config) {
    $null = New-SDPrivateDirectory $Config
    $settings = New-DistributionSettings $Data $dataRoot $Release $Browser
    foreach ($component in $components) {
        Save-SDConfig (Join-Path $Config "$component.sdc") @{settings = $settings[$component]}
    }
    return $settings.Api
}

function Invoke-DistributionFresh($Data, [string]$Release, [string]$Browser, [string]$Config) {
    foreach ($directory in @('Private','Storage','Keys','Logs/Api','Logs/Web')) {
        $null = New-SDPrivateDirectory (Join-Path $dataRoot $directory)
    }
    [IO.File]::Copy((Assert-SDPath $Data.Pfx), (Join-Path $dataRoot 'Private/server.pfx'), $false)
    if (Test-DistributionSupabase $Data) {
        [IO.File]::Copy((Assert-SDPath $Data.SupabaseCa), (Join-Path $dataRoot 'Private/supabase-ca.crt'), $true)
        $null = Initialize-DistributionConfig $Data $Release $Browser $Config
        $apiConfig = Join-Path $Config 'Api.sdc'
        if ($Data['SupabaseMode'] -eq $supabaseFresh) {
            # Supabase no admite bases sd_ propias: --sd-managed-postgres permite el alta en "postgres" (esquema sistemadocs).
            $managedFlag = @(if ($Data.Database -ceq 'postgres') { '--sd-managed-postgres' })
            Invoke-DistributionApi $Release $apiConfig (@('--sd-migrate-empty') + $managedFlag)
            $bootstrap = @{
                SISTEMADOCS_BOOTSTRAP_EMAIL = $Data.AdminEmail
                SISTEMADOCS_BOOTSTRAP_PASSWORD = $Data.AdminPassword
                SISTEMADOCS_BOOTSTRAP_INSTITUTION = $Data.Institution
            }
            Invoke-DistributionApi $Release $apiConfig (@('--sd-bootstrap-installation','--confirm-global-access') + $managedFlag) $bootstrap
        }
        # Con una base existente solo se comprueba que el esquema coincide con esta versión; no se escribe nada.
        Invoke-DistributionApi $Release $apiConfig @('--sd-check-schema')
        return
    }
    $ca = Join-Path $dataRoot 'Private/mysql-ca.pem'
    if ($Data.DbHost -ne '127.0.0.1') { [IO.File]::Copy((Assert-SDPath $Data.MySqlCa), $ca, $false) }
    $adminConfig = Join-Path $dataRoot 'Private/migrate.sdc'
    $api = Initialize-DistributionConfig $Data $Release $Browser $Config
    try {
        $api['ConnectionStrings:DefaultConnection'] = New-DistributionConnection $Data $Data.MigrationUser $Data.MigrationPassword $ca
        Save-SDConfig $adminConfig @{settings = $api}
        Invoke-DistributionApi $Release $adminConfig @('--sd-migrate-empty')
    } finally {
        if (Test-Path -LiteralPath $adminConfig) { Remove-Item -LiteralPath $adminConfig -Force }
    }
    $bootstrap = @{
        SISTEMADOCS_BOOTSTRAP_EMAIL = $Data.AdminEmail
        SISTEMADOCS_BOOTSTRAP_PASSWORD = $Data.AdminPassword
        SISTEMADOCS_BOOTSTRAP_INSTITUTION = $Data.Institution
    }
    Invoke-DistributionApi $Release (Join-Path $Config 'Api.sdc') @('--sd-bootstrap-installation','--confirm-global-access') $bootstrap
    Invoke-DistributionApi $Release (Join-Path $Config 'Api.sdc') @('--sd-check-schema')
}

function Backup-Distribution($Data, [string]$PreviousRelease, [string]$PreviousId, $BackupInput) {
    $dbCa = Join-Path $dataRoot 'Private/mysql-ca.pem'
    if (-not $BackupInput.User -or -not $BackupInput.Password) { throw 'Indica la cuenta de respaldo aprovisionada por TI.' }
    $bin = Assert-SDPath $BackupInput.BinDirectory
    foreach ($name in @('mysql.exe','mysqldump.exe')) {
        $tool = Get-Item -LiteralPath (Assert-SDPath (Join-Path $bin $name))
        $signature = Get-AuthenticodeSignature -LiteralPath $tool.FullName
        if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.GetNameInfo([Security.Cryptography.X509Certificates.X509NameType]::SimpleName,$false) -notmatch '^Oracle(?: America, Inc\.)?$') {
            throw 'Las herramientas de respaldo deben tener firma válida de Oracle.'
        }
    }
    $mysql = @{
        Host = $Data.DbHost; Port = [int]$Data.DbPort
        User = $BackupInput.User; Password = $BackupInput.Password; BinDirectory = $bin
        SslMode = $(if ($Data.DbHost -eq '127.0.0.1') { 'REQUIRED' } else { 'VERIFY_IDENTITY' })
        SslCa = $dbCa
    }
    $backupConfig = Join-Path $dataRoot 'Private/maintenance-backup.sdc'
    try {
        Save-SDConfig $backupConfig @{backup = @{
            Root = Join-Path $dataRoot 'Backups'; Storage = Join-Path $dataRoot 'Storage'
            Keys = Join-Path $dataRoot 'Keys'; Services = @(); Database = Get-DistributionDatabase $Data.Database
            Version = $PreviousId; ProtectionMode = 'DpapiMachine'; MySql = $mysql
        }}
        $result = & (Join-Path $PreviousRelease 'scripts/Operations/Backup.ps1') -ConfigPath $backupConfig -SkipRetention | ConvertFrom-Json
        $null = Test-SDBackup $result.backup
        Write-DistributionStatus 'Respaldo verificado'
    } finally {
        if (Test-Path -LiteralPath $backupConfig) { Remove-Item -LiteralPath $backupConfig -Force }
    }
}

# Con Supabase la base tiene sus propios respaldos en la nube; aquí se copian los archivos y las claves locales.
function Backup-DistributionFiles([string]$PreviousId) {
    $target = Join-Path $dataRoot "Backups/archivos-$PreviousId-$([DateTime]::UtcNow.ToString('yyyyMMddHHmmss'))"
    $null = New-SDPrivateDirectory (Join-Path $dataRoot 'Backups')
    foreach ($folder in @('Storage','Keys')) {
        $source = Join-Path $dataRoot $folder
        if (Test-Path -LiteralPath $source) { Copy-SDTree $source (Join-Path $target $folder) }
    }
    Write-DistributionStatus 'Respaldo de archivos y claves copiado. La base de Supabase se respalda en Supabase.'
}

function Save-DistributionState($State) {
    $next = Join-Path $dataRoot "Private/state-$([guid]::NewGuid().ToString('N')).sdc"
    Save-SDConfig $next $State
    [IO.File]::Move($next, $statePath, $true)
}

function Repair-DistributionPackage([string]$Release, [string]$Package) {
    $staged = Join-Path $releaseRoot ("staging-" + [Guid]::NewGuid().ToString('N'))
    Copy-SDTree $Package $staged
    $null = Test-DistributionPackage $staged
    if (Test-Path -LiteralPath $Release) {
        $quarantined = Join-Path $releaseRoot ("retired-" + [Guid]::NewGuid().ToString('N'))
        [IO.Directory]::Move($Release, $quarantined)
        try { [IO.Directory]::Move($staged, $Release) }
        catch { [IO.Directory]::Move($quarantined, $Release); throw }
    } else { [IO.Directory]::Move($staged, $Release) }
}

function Restore-DistributionBrowser([string]$Package, [string]$PreviousRelease) {
    $target = Join-Path $Package 'Browser'
    $browser = Get-Content -LiteralPath (Join-Path $target 'manifest.json') -Raw | ConvertFrom-Json
    $expected = "https://storage.googleapis.com/chrome-for-testing-public/$($browser.browserVersion)/win64/chrome-win64.zip"
    if ($browser.provider -ne 'ChromeForTesting' -or $browser.browserVersion -cnotmatch '^\d+\.\d+\.\d+\.\d+$' -or
        $browser.source -cne $expected -or $browser.archiveSha256 -cnotmatch '^[0-9a-f]{64}$') {
        throw 'El manifiesto del navegador no identifica un ZIP oficial verificado.'
    }
    if ($PreviousRelease) {
        try {
            $null = Test-DistributionPackage $PreviousRelease
            $existing = Join-Path $PreviousRelease 'Browser'
            if ((Get-FileHash (Join-Path $existing 'manifest.json')).Hash -eq (Get-FileHash (Join-Path $target 'manifest.json')).Hash) {
                Copy-SDTree (Join-Path $existing 'chrome-win64') (Join-Path $target 'chrome-win64')
                return
            }
        } catch { Write-DistributionStatus 'Se descargará el navegador para reparar la copia local.' }
    }
    $archive = Join-Path $PSScriptRoot "chrome-$([guid]::NewGuid().ToString('N')).zip"
    try {
        Write-DistributionStatus 'Descargando Chrome for Testing fijado para Playwright'
        Invoke-WebRequest -Uri $expected -OutFile $archive -TimeoutSec 900
        if ((Get-FileHash -LiteralPath $archive).Hash.ToLowerInvariant() -cne $browser.archiveSha256) {
            throw 'El SHA-256 del navegador no coincide.'
        }
        [IO.Compression.ZipFile]::ExtractToDirectory($archive, $target)
    } finally {
        if (Test-Path -LiteralPath $archive) { Remove-Item -LiteralPath $archive -Force }
    }
}

