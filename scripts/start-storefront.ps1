$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $projectRoot
$envFile = Join-Path $projectRoot '.env'
if (Test-Path -LiteralPath $envFile) {
    foreach ($line in [System.IO.File]::ReadAllLines($envFile)) {
        if ($line -match '^SHOPPING_PROXY_KEY=(.+)$') { $env:SHOPPING_PROXY_KEY = $Matches[1] }
    }
}
$env:PORT = '4200'
$env:API_ORIGIN = 'http://127.0.0.1:5080'
$env:SITE_ORIGIN = 'https://localhost:7080'
$env:STOREFRONT_IMAGE_ORIGINS = 'https://localhost:7080'
$workspaceNode=Join-Path $projectRoot '.tools/node/node-v24.22.2-win-x64/node.exe'
if(Test-Path -LiteralPath $workspaceNode){& $workspaceNode dist/storefront/server/server.mjs}else{& node dist/storefront/server/server.mjs}
exit $LASTEXITCODE
