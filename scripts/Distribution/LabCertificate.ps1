function Initialize-DistributionLabCertificate {
    $folder = New-SDPrivateDirectory (Join-Path $dataRoot 'Private/Laboratorio')
    $secret = Join-Path $folder 'certificate.sdc'
    if (-not (Test-Path -LiteralPath $secret)) {
        $folder = New-SDPrivateDirectory (Join-Path $folder ([Guid]::NewGuid().ToString('N')))
        $pfx = Join-Path $folder 'localhost.pfx'
        $cer = Join-Path $folder 'ca.cer'
        $password = New-DistributionPassword
        $secure = ConvertTo-SecureString $password -AsPlainText -Force
        $id = [Guid]::NewGuid().ToString('N').Substring(0,12)
        $rootCert = $leaf = $null
        try {
            $rootCert = New-SelfSignedCertificate -Type Custom -Subject "CN=SistemaDocs Laboratorio $id" -CertStoreLocation Cert:/CurrentUser/My -KeyUsage CertSign,CRLSign -TextExtension '2.5.29.19={critical}{text}ca=TRUE&pathlength=0' -NotAfter (Get-Date).AddDays(30)
            $leaf = New-SelfSignedCertificate -Type Custom -Subject 'CN=localhost' -Signer $rootCert -CertStoreLocation Cert:/CurrentUser/My -KeyUsage DigitalSignature,KeyEncipherment -TextExtension @('2.5.29.17={text}DNS=localhost','2.5.29.37={text}1.3.6.1.5.5.7.3.1') -NotAfter (Get-Date).AddDays(30).AddMinutes(-1)
            $null = Export-Certificate -Cert $rootCert -FilePath $cer
            $null = Export-PfxCertificate -Cert $leaf -FilePath $pfx -Password $secure -ChainOption EndEntityCertOnly
            Save-SDConfig $secret @{Cer=$cer; Pfx=$pfx; Password=$password; Thumbprint=$rootCert.Thumbprint}
        } finally {
            foreach ($cert in @($leaf, $rootCert)) {
                if ($cert) { Remove-Item -LiteralPath "Cert:/CurrentUser/My/$($cert.Thumbprint)" -DeleteKey -ErrorAction SilentlyContinue }
            }
            $secure.Dispose()
        }
    }
    $lab = Read-SDConfig $secret
    $null = Assert-SDChild $lab.Cer (Split-Path -Parent $secret)
    $null = Assert-SDChild $lab.Pfx (Split-Path -Parent $secret)
    $ca = [Security.Cryptography.X509Certificates.X509Certificate2]::new($lab.Cer)
    try {
        if ($ca.Thumbprint -cne $lab.Thumbprint -or $ca.NotAfter -le (Get-Date)) {
            throw 'La CA de laboratorio guardada cambió o caducó.'
        }
        if (-not (Test-Path -LiteralPath "Cert:/LocalMachine/Root/$($lab.Thumbprint)")) {
            $null = Import-Certificate -FilePath $lab.Cer -CertStoreLocation Cert:/LocalMachine/Root
        }
    } finally { $ca.Dispose() }
    return $lab
}

function Remove-DistributionLabTrust {
    $secret = Join-Path $dataRoot 'Private/Laboratorio/certificate.sdc'
    if (Test-Path -LiteralPath $secret) {
        $lab = Read-SDConfig $secret
        if ($lab.Thumbprint -cnotmatch '^[A-F0-9]{40}$') { throw 'Huella de la CA de laboratorio inválida.' }
        $location = "Cert:/LocalMachine/Root/$($lab.Thumbprint)"
        if (Test-Path -LiteralPath $location) { Remove-Item -LiteralPath $location }
    }
}
