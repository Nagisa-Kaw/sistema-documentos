[CmdletBinding()]
param([Parameter(Mandatory)][string]$Destination,[Parameter(Mandatory)][string]$LanAddress)
. "$PSScriptRoot/../Operations/Common.ps1"
$address=$null
if(-not [Net.IPAddress]::TryParse($LanAddress,[ref]$address)) { throw 'IP LAN inválida.' }
if(-not $env:SISTEMADOCS_QA_CERT_PASSWORD) { throw 'Password del PFX mediante entrada externa, nunca argumento.' }
if(Test-Path -LiteralPath $Destination) { throw 'Carpeta QA nueva obligatoria.' }
$null=New-SDPrivateDirectory $Destination
$root=New-SelfSignedCertificate -Type Custom -Subject 'CN=SistemaDocumentos QA temporal' -CertStoreLocation Cert:\CurrentUser\My -KeyAlgorithm RSA -KeyLength 2048 -HashAlgorithm SHA256 -KeyUsage CertSign,CRLSign,DigitalSignature -TextExtension @('2.5.29.19={critical}{text}ca=TRUE') -NotAfter (Get-Date).AddDays(30)
$leaf=New-SelfSignedCertificate -Type Custom -Subject 'CN=sistemadocs-qa.local' -Signer $root -CertStoreLocation Cert:\CurrentUser\My -KeyAlgorithm RSA -KeyLength 2048 -HashAlgorithm SHA256 -KeyUsage DigitalSignature,KeyEncipherment -TextExtension @("2.5.29.17={text}DNS=localhost&DNS=sistemadocs-qa.local&IPAddress=$LanAddress",'2.5.29.37={text}1.3.6.1.5.5.7.3.1') -NotAfter (Get-Date).AddDays(14)
$password=ConvertTo-SecureString $env:SISTEMADOCS_QA_CERT_PASSWORD -AsPlainText -Force
Export-PfxCertificate -Cert $leaf -FilePath (Join-Path $Destination 'server-qa.pfx') -Password $password | Out-Null
Export-Certificate -Cert $root -FilePath (Join-Path $Destination 'root-qa.cer') | Out-Null
Import-Certificate -FilePath (Join-Path $Destination 'root-qa.cer') -CertStoreLocation Cert:\CurrentUser\Root | Out-Null
Remove-Item Env:SISTEMADOCS_QA_CERT_PASSWORD -ErrorAction SilentlyContinue
[pscustomobject]@{ status='QA only'; expiresUtc=$leaf.NotAfter.ToUniversalTime().ToString('O'); rootCertificate=(Join-Path $Destination 'root-qa.cer') } | ConvertTo-Json -Compress
