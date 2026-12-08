# Settings and preflight shared by the interactive installer and isolated QA.
function Get-DistributionOrigin([string]$Value) {
    $uri = $null
    if (-not [Uri]::TryCreate($Value.Trim(), [UriKind]::Absolute, [ref]$uri) -or
        $uri.Scheme -ne 'https' -or $uri.PathAndQuery -ne '/' -or $uri.Fragment -or $uri.UserInfo -or
        $uri.HostNameType -notin @('Dns','IPv4') -or $uri.Port -lt 443) {
        throw 'Indica un origen HTTPS con DNS o IPv4, puerto 443 o superior y sin rutas ni credenciales.'
    }
    return $uri
}

$supabaseEngine = 'Supabase (PostgreSQL en la nube)'
$supabaseConnect = 'Conectar a una base que ya tiene datos de SistemaDocs'
$supabaseFresh = 'Base vacía: crear las tablas y el administrador'

function Test-DistributionSupabase($Data) {
    return ($Data -is [hashtable] -and $Data['Engine'] -eq $supabaseEngine) -or
        ($Data -isnot [hashtable] -and $Data.PSObject.Properties['Engine'] -and $Data.Engine -eq $supabaseEngine)
}

function Get-DistributionDatabase([string]$Database, [switch]$Supabase) {
    # Supabase solo expone la base administrada "postgres"; las tablas viven en el esquema dedicado "sistemadocs".
    if ($Supabase -and $Database -ceq 'postgres') { return $Database }
    if ($Database -cnotmatch '^sd_[a-z0-9_]{1,56}$') {
        throw 'La base exclusiva debe comenzar por sd_ y usar minúsculas, números o guion bajo.'
    }
    return $Database
}

# Convierte la URI de Supabase (Connect > Session pooler) en los campos de base del instalador.
function ConvertFrom-DistributionSupabaseUri([string]$Uri) {
    $match = [regex]::Match($Uri.Trim(), '^postgres(?:ql)?://(?<u>[^:@/\s]+)(?::[^@\s]*)?@(?<h>[^:/?\s]+)(?::(?<p>\d{1,5}))?(?:/(?<d>[^?\s]*))?(?:\?\S*)?$')
    if (-not $match.Success) { throw 'Indica la URI de Supabase que empieza con postgresql:// (Connect > Session pooler).' }
    $database = if ($match.Groups['d'].Value) { [Uri]::UnescapeDataString($match.Groups['d'].Value) } else { 'postgres' }
    return @{
        DbHost = $match.Groups['h'].Value
        DbPort = $(if ($match.Groups['p'].Value) { $match.Groups['p'].Value } else { '5432' })
        Database = $database
        RuntimeUser = [Uri]::UnescapeDataString($match.Groups['u'].Value)
    }
}

function Assert-DistributionCertificate([string]$Path, [string]$Password, [Uri[]]$Origins, [switch]$Lab) {
    $certificates = [Security.Cryptography.X509Certificates.X509Certificate2Collection]::new()
    $chain = [Security.Cryptography.X509Certificates.X509Chain]::new($true)
    try {
        $flags = [Security.Cryptography.X509Certificates.X509KeyStorageFlags]::EphemeralKeySet
        $certificates.Import((Assert-SDPath $Path), $Password, $flags)
        $leaves = @($certificates | Where-Object HasPrivateKey)
        if ($leaves.Count -ne 1) { throw 'El PFX debe contener exactamente un certificado con clave privada.' }
        $certificate = $leaves[0]
        foreach ($origin in $Origins) {
            if (-not $certificate.MatchesHostname($origin.IdnHost, $false, $false)) {
                throw 'El SAN del PFX debe cubrir los orígenes de API y Web.'
            }
        }
        $chain.ChainPolicy.ExtraStore.AddRange($certificates)
        $chain.ChainPolicy.ApplicationPolicy.Add([Security.Cryptography.Oid]::new('1.3.6.1.5.5.7.3.1')) | Out-Null
        $chain.ChainPolicy.UrlRetrievalTimeout = [TimeSpan]::FromSeconds(10)
        if ($Lab) { $chain.ChainPolicy.RevocationMode = 'NoCheck' }
        if (-not $chain.Build($certificate)) { throw 'Windows no pudo verificar la cadena TLS de servidor. Revisa vigencia, CA y revocación.' }
    } finally {
        $chain.Dispose()
        foreach ($certificate in $certificates) { $certificate.Dispose() }
    }
}

function New-DistributionConnection($InputData, [string]$User, [string]$Password, [string]$CaPath) {
    $connection = [Data.Common.DbConnectionStringBuilder]::new()
    if (Test-DistributionSupabase $InputData) {
        # Npgsql. Producción exige VerifyFull con la CA de Supabase. Pool pequeño para el límite de conexiones del plan.
        $connection['Host'] = $InputData.DbHost
        $connection['Port'] = [int]$InputData.DbPort
        $connection['Database'] = Get-DistributionDatabase $InputData.Database -Supabase
        $connection['Username'] = $User
        $connection['Password'] = $Password
        $connection['SSL Mode'] = 'VerifyFull'
        $connection['Root Certificate'] = $CaPath
        $connection['Channel Binding'] = 'Disable'
        $connection['Timeout'] = 30
        $connection['Command Timeout'] = 120
        $connection['Keepalive'] = 30
        $connection['Maximum Pool Size'] = 6
        $connection['Minimum Pool Size'] = 0
        $connection['Connection Idle Lifetime'] = 60
        return $connection.ConnectionString
    }
    $connection['Server'] = $InputData.DbHost
    $connection['Port'] = [int]$InputData.DbPort
    $connection['Database'] = Get-DistributionDatabase $InputData.Database
    $connection['User ID'] = $User
    $connection['Password'] = $Password
    $connection['SslMode'] = 'Required'
    if ($InputData.DbHost -ne '127.0.0.1') {
        $connection['SslMode'] = 'VerifyFull'
        $connection['SslCa'] = $CaPath
    }
    return $connection.ConnectionString
}

function Test-DistributionPackage([string]$Package) {
    $manifestPath = Assert-SDChild (Join-Path $Package 'manifest.json') $Package
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    if ($manifest.schema -ne 1 -or $manifest.kind -ne 'SistemaDocumentosWindows' -or
        $manifest.platform -ne 'win-x64' -or $manifest.selfContained -ne $true -or
        $manifest.sourceCommit -cnotmatch '^[0-9a-f]{40}$') { throw 'Manifiesto de publicación inválido.' }
    $entries = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
    foreach ($expected in $manifest.files) { $entries.Add([string]$expected.path, $expected) }
    foreach ($item in Get-ChildItem -LiteralPath $Package -Recurse -Force) {
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'El paquete contiene un enlace.' }
        $path = [IO.Path]::GetRelativePath($Package, $item.FullName).Replace('\','/')
        if ($item.PSIsContainer -or $path -ceq 'manifest.json') { continue }
        $expected = $null
        if (-not $entries.TryGetValue($path, [ref]$expected) -or $expected.bytes -ne $item.Length) {
            throw 'El contenido del paquete difiere del manifiesto.'
        }
        $stream = [IO.File]::OpenRead($item.FullName)
        try { $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)).ToLowerInvariant() }
        finally { $stream.Dispose() }
        if ($expected.sha256 -cne $hash) { throw 'La integridad del paquete no coincide con el manifiesto.' }
        $null = $entries.Remove($path)
    }
    if ($entries.Count) { throw 'El paquete no incluye todos los archivos del manifiesto.' }
    $browserRoot = Join-Path $Package 'Browser'
    $browser = Get-Content -LiteralPath (Assert-SDChild (Join-Path $browserRoot 'manifest.json') $Package) -Raw | ConvertFrom-Json
    $browserPath = Assert-SDChild (Join-Path $browserRoot $browser.executable) $browserRoot
    foreach ($file in @($browserPath, (Join-Path $Package 'Api/SistemaDocumentos.Api.exe'), (Join-Path $Package 'Web/SistemaDocumentos.Web.exe'))) {
        if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw 'Paquete incompleto. Se requiere API, Web y navegador de renderizado.' }
    }
    [pscustomobject]@{
        Id = (Get-FileHash -LiteralPath $manifestPath -Algorithm SHA256).Hash.ToLowerInvariant().Substring(0,24)
        Browser = [IO.Path]::GetRelativePath($Package, $browserPath)
        Commit = $manifest.sourceCommit
        Dirty = $manifest.sourceDirty
    }
}

function New-DistributionSettings($Data, [string]$DataRoot, [string]$Release, [string]$Browser) {
    $apiOrigin = Get-DistributionOrigin $Data.ApiUrl
    $webOrigin = Get-DistributionOrigin $Data.WebUrl
    $base = @{
        'DataProtection:KeysPath' = Join-Path $DataRoot 'Keys'
        'DataProtection:ProtectionMode' = 'DpapiMachine'
        'Storage:RootPath' = Join-Path $DataRoot 'Storage'
        'Kestrel:Certificates:Default:Path' = Join-Path $DataRoot 'Private/server.pfx'
        'Kestrel:Certificates:Default:Password' = $Data.PfxPassword
    }
    $api = $base + @{
        urls = "https://$($Data.Bind):$($apiOrigin.Port)"
        AllowedHosts = $apiOrigin.IdnHost
        'Documentos:PublicBaseUrl' = $webOrigin.GetLeftPart([UriPartial]::Authority)
        'Cors:AllowedOrigins:0' = $webOrigin.GetLeftPart([UriPartial]::Authority)
        'Rendering:ExecutablePath' = Join-Path $Release $Browser
        'Operations:LogDirectory' = Join-Path $DataRoot 'Logs/Api'
        'Operations:ServiceName' = 'SistemaDocumentos-Distribucion.Api'
    }
    if (Test-DistributionSupabase $Data) {
        $ca = Join-Path $DataRoot 'Private/supabase-ca.crt'
        $api['Database:Provider'] = 'PostgreSql'
        $api['ConnectionStrings:DefaultConnection'] = New-DistributionConnection $Data $Data.RuntimeUser $Data.RuntimePassword $ca
        $api['Operations:DatabaseCaPath'] = $ca
    } else {
        $api['ConnectionStrings:DefaultConnection'] = New-DistributionConnection $Data $Data.RuntimeUser $Data.RuntimePassword (Join-Path $DataRoot 'Private/mysql-ca.pem')
        if ($Data.DbHost -ne '127.0.0.1') { $api['Operations:MySqlCaPath'] = Join-Path $DataRoot 'Private/mysql-ca.pem' }
    }
    $web = $base + @{
        urls = "https://$($Data.Bind):$($webOrigin.Port)"
        AllowedHosts = $webOrigin.IdnHost
        'Api:BaseUrl' = $apiOrigin.GetLeftPart([UriPartial]::Authority)
        'Operations:LogDirectory' = Join-Path $DataRoot 'Logs/Web'
        'Operations:ServiceName' = 'SistemaDocumentos-Distribucion.Web'
    }
    return @{ Api = $api; Web = $web }
}

