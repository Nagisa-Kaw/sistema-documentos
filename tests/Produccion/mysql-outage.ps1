param([Parameter(Mandatory=$true)][string]$ApiBaseUrl)
$ErrorActionPreference = 'Stop'
$service = Get-Service -Name MySQL80
if ($service.Status -ne 'Running') { throw 'MySQL80 no estaba activo antes de la prueba.' }
$stopped = $false
$ready = $null
$failure = $null
try {
    Stop-Service -Name MySQL80
    (Get-Service -Name MySQL80).WaitForStatus('Stopped', [TimeSpan]::FromSeconds(15))
    $stopped = $true
    $response = Invoke-WebRequest -Uri ($ApiBaseUrl + '/health/ready') -Headers @{ Host='sistemadocs.test'; 'X-Forwarded-Proto'='https' } -SkipHttpErrorCheck
    $ready = [int]$response.StatusCode
    if ($ready -ne 503) { throw 'Readiness no indicó la caída de MySQL.' }
} catch {
    $failure = $_.Exception.GetType().Name
} finally {
    if ((Get-Service -Name MySQL80).Status -ne 'Running') {
        Start-Service -Name MySQL80
        (Get-Service -Name MySQL80).WaitForStatus('Running', [TimeSpan]::FromSeconds(20))
    }
}
[pscustomobject]@{ actualServiceStopped=$stopped; readiness=$ready; mysqlRestored=((Get-Service MySQL80).Status -eq 'Running'); failureType=$failure } | ConvertTo-Json -Compress
