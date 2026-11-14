$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'load-api-environment.ps1')
& (Join-Path $PSScriptRoot 'dotnet.ps1') run --project (Join-Path $projectRoot 'services/api') --configuration Release --no-build --no-launch-profile -- --prepare-shipping
exit $LASTEXITCODE
