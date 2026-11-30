# Shared by Windows PowerShell 5.1 setup and the PowerShell 7 controller.
function Get-VerifiedAsset([string]$Name, $Asset, [string]$Directory, [scriptblock]$Log) {
    $file = Join-Path $Directory $Asset.File
    if ([IO.File]::Exists($file)) {
        & $Log "Verificando $Name incluido en el instalador"
    } else {
        & $Log "Descargando $Name desde el proveedor oficial"
        try {
            Invoke-WebRequest -Uri $Asset.Url -OutFile $file -UseBasicParsing -TimeoutSec 900
        } catch {
            throw "No se pudo descargar $Name desde el proveedor oficial. Revisa la conexión de este equipo."
        }
    }
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $Asset.Sha256) {
        Remove-Item -LiteralPath $file -Force
        throw "El SHA-256 de $Name no coincide."
    }
    $signature = Get-AuthenticodeSignature -LiteralPath $file
    if ($signature.Status -ne 'Valid' -or
        $signature.SignerCertificate.GetNameInfo('SimpleName', $false) -notmatch $Asset.Signer) {
        throw "La firma Authenticode de $Name no es válida."
    }
    & $Log "SHA-256 y firma de $Name verificados"
    return $file
}
