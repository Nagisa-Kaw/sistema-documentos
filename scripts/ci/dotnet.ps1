param([Parameter(Mandatory=$true)][string]$OutputDirectory)
$ErrorActionPreference='Stop'
$root=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Push-Location $root
try {
    New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
    & dotnet restore SistemaDocumentos.slnx
    if($LASTEXITCODE -ne 0){throw 'Solution restore failed'}
    & dotnet build SistemaDocumentos.slnx -c Release --no-restore --nologo
    if($LASTEXITCODE -ne 0){throw 'Solution build failed'}
    # Only these programs are pure. Other historical harnesses can use UserSecrets/MySQL.
    $pure=@('LotesExcel','VariablesCatalogo','PreviewVariables','ValidacionEstados')
    foreach($name in $pure){
        $project=Join-Path $root ('tests/'+$name+'/'+$name+'.csproj')
        & dotnet build $project -c Release --nologo
        if($LASTEXITCODE -ne 0){throw ('Pure project build failed: '+$name)}
        & dotnet (Join-Path $root ('tests/'+$name+'/bin/Release/net10.0/'+$name+'.dll'))
        if($LASTEXITCODE -ne 0){throw ('Pure regression failed: '+$name)}
    }
    $report=Join-Path $OutputDirectory 'nuget.json'
    & dotnet list SistemaDocumentos.slnx package --vulnerable --include-transitive --format json | Set-Content -LiteralPath $report -Encoding utf8
    if($LASTEXITCODE -ne 0){throw 'NuGet advisory query failed'}
    $data=Get-Content -LiteralPath $report -Raw|ConvertFrom-Json
    $findings=@()
    foreach($project in $data.projects){foreach($framework in $project.frameworks){foreach($package in @($framework.topLevelPackages)+@($framework.transitivePackages)){
        if($package.vulnerabilities){$findings+=$package}
    }}}
    if($findings.Count -ne 0){throw 'NuGet reported vulnerable dependencies; inspect nuget.json'}
    $manifest=@()
    foreach($item in @(@('backend/SistemaDocumentos.Api/SistemaDocumentos.Api.csproj','api','SistemaDocumentos.Api'),@('web/SistemaDocumentos.Web/SistemaDocumentos.Web.csproj','web','SistemaDocumentos.Web'))){
        $destination=Join-Path $OutputDirectory $item[1]
        & dotnet publish $item[0] -c Release --no-restore -o $destination --nologo
        if($LASTEXITCODE -ne 0){throw ('Publish failed: '+$item[1])}
        foreach($suffix in @('.dll','.deps.json','.runtimeconfig.json')){
            $file=Join-Path $destination ($item[2]+$suffix)
            if(-not(Test-Path -LiteralPath $file)){throw 'Required build artifact missing'}
            $manifest+=@{component=$item[1];file=[IO.Path]::GetFileName($file);sha256=(Get-FileHash -LiteralPath $file).Hash;bytes=(Get-Item -LiteralPath $file).Length}
        }
    }
    $manifest|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $OutputDirectory 'artifact-integrity.json') -Encoding utf8
    'Pure regressions, dependency check and ephemeral artifact integrity passed.'
} finally {Pop-Location}
