. (Join-Path $PSScriptRoot 'load-api-environment.ps1')
& (Join-Path $PSScriptRoot 'dotnet.ps1') run --project (Join-Path $projectRoot 'services/api') --launch-profile https
exit $LASTEXITCODE
