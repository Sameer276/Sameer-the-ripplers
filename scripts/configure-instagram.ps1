# Private local configuration only. Never pass the token as a command argument.
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$privateToken = Read-Host 'Instagram Unified Login access token (hidden)' -AsSecureString
if ($privateToken.Length -eq 0) { throw 'No token supplied; existing configuration was preserved.' }
$tokenPointer = [IntPtr]::Zero
$previousEncoding = $OutputEncoding
try {
    $tokenPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($privateToken)
    $payload = @{ 'Instagram:AccessToken' = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($tokenPointer) } | ConvertTo-Json -Compress
    $OutputEncoding = New-Object System.Text.UTF8Encoding($false)
    $payload | & (Join-Path $PSScriptRoot 'dotnet.ps1') user-secrets set --project (Join-Path $projectRoot 'services/api')
    if ($LASTEXITCODE -ne 0) { throw 'Could not update .NET User Secrets.' }
    Write-Output 'Instagram token saved privately. Restart the development API after changing tokens.'
} finally {
    $payload = $null
    $OutputEncoding = $previousEncoding
    if ($tokenPointer -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($tokenPointer) }
    $privateToken.Dispose()
}
