$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$envFile = Join-Path $projectRoot '.env'
function New-LocalSecret([switch]$Hex) {
    $secretBytes = New-Object byte[] 32
    $generator = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $generator.GetBytes($secretBytes) } finally { $generator.Dispose() }
    if ($Hex) { return [BitConverter]::ToString($secretBytes).Replace('-', '').ToLowerInvariant() }
    return [Convert]::ToBase64String($secretBytes)
}
$settings = @(
    'POSTGRES_DB=ripplers',
    'POSTGRES_USER=ripplers',
    ('POSTGRES_PASSWORD=' + (New-LocalSecret)),
    ('REDIS_PASSWORD=' + (New-LocalSecret)),
    ('GARAGE_RPC_SECRET=' + (New-LocalSecret -Hex)),
    ('GARAGE_ADMIN_TOKEN=' + (New-LocalSecret)),
    ('GARAGE_DEFAULT_ACCESS_KEY=GK' + (New-LocalSecret -Hex).Substring(0, 32)),
    ('GARAGE_DEFAULT_SECRET_KEY=' + (New-LocalSecret -Hex)),
    ('SHOPPING_PROXY_KEY=' + (New-LocalSecret -Hex))
)
if (Test-Path -LiteralPath $envFile) {
    $existing = [System.IO.File]::ReadAllLines($envFile)
    $existingKeys = @($existing | Where-Object { $_ -match '^[A-Z_]+=' } | ForEach-Object { $_.Split('=')[0] })
    $missing = @($settings | Where-Object { $_.Split('=')[0] -notin $existingKeys })
    if ($missing.Count -gt 0) { [System.IO.File]::AppendAllLines($envFile, [string[]]$missing, (New-Object System.Text.UTF8Encoding($false))) }
    Write-Output 'Local environment ready. Existing values preserved; missing keys added. Values are not printed.'
    exit 0
}
[System.IO.File]::WriteAllLines($envFile, [string[]]$settings, (New-Object System.Text.UTF8Encoding($false)))
Write-Output 'Created ignored .env with random local credentials. Values are not printed.'
