$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$envFile = Join-Path $projectRoot '.env'
if (Test-Path -LiteralPath $envFile) {
    $settings = @{}
    foreach ($line in [System.IO.File]::ReadAllLines($envFile)) {
        if ($line -match '^([A-Z_]+)=(.*)$') { $settings[$Matches[1]] = $Matches[2] }
    }
    $env:ConnectionStrings__Postgres = 'Host=127.0.0.1;Database=' + $settings['POSTGRES_DB'] + ';Username=' + $settings['POSTGRES_USER'] + ';Password=' + $settings['POSTGRES_PASSWORD'] + ';Timeout=5'
    $env:ConnectionStrings__Redis = '127.0.0.1:6379,password=' + $settings['REDIS_PASSWORD'] + ',abortConnect=false'
    $env:ObjectStorage__HealthEndpoint = 'http://127.0.0.1:3903/health'
    $env:ObjectStorage__ServiceUrl = 'http://127.0.0.1:3900'
    $env:ObjectStorage__AccessKey = $settings['GARAGE_DEFAULT_ACCESS_KEY']
    $env:ObjectStorage__SecretKey = $settings['GARAGE_DEFAULT_SECRET_KEY']
    $env:ObjectStorage__Region = 'garage'
    $env:ObjectStorage__Bucket = 'ripplers-media'
    if ($settings['SHOPPING_PROXY_KEY']) { $env:Shopping__ProxyKey = $settings['SHOPPING_PROXY_KEY'] }
    $env:Catalog__MediaBaseUrl = 'https://localhost:7080/api/v1/catalog/assets/'
}
if (-not $env:DataProtection__KeysPath) { $env:DataProtection__KeysPath = Join-Path $projectRoot '.local/data-protection' }
