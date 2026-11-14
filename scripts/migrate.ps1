. (Join-Path $PSScriptRoot 'load-api-environment.ps1')
& (Join-Path $PSScriptRoot 'dotnet.ps1') run --project (Join-Path $projectRoot 'services/api') --configuration Release --no-launch-profile -- --migrate
exit $LASTEXITCODE
