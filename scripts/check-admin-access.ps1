param([string]$ApiBase = 'https://localhost:7080')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'private-json.ps1')
$target = [Uri]$ApiBase
if (-not $target.IsAbsoluteUri -or $target.Scheme -ne 'https' -or $target.UserInfo -or $target.Query -or $target.Fragment) { throw 'Use an absolute HTTPS API URL without credentials, query, or fragment.' }
$adminEmail = Read-Host 'Administrator email'
$adminSecret = Read-Host 'Password' -AsSecureString
$secretPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($adminSecret)
$signedIn = $false
$verified = $false
try {
    $token = Invoke-RestMethod -Uri "$ApiBase/api/v1/auth/admin/csrf" -SessionVariable adminSession -MaximumRedirection 0
    $body = @{ email = $adminEmail; password = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($secretPointer) } | ConvertTo-Json -Compress
    $body = ConvertTo-AsciiJsonText $body
    $null = Invoke-RestMethod -Uri "$ApiBase/api/v1/auth/admin/login" -Method Post -WebSession $adminSession -Headers @{ 'X-CSRF-TOKEN' = $token.token } -ContentType 'application/json' -Body $body -MaximumRedirection 0
    $signedIn = $true
    $body = $null
    $identity = Invoke-RestMethod -Uri "$ApiBase/api/v1/auth/admin/me" -WebSession $adminSession -MaximumRedirection 0
    $status = Invoke-RestMethod -Uri "$ApiBase/api/v1/admin/status" -WebSession $adminSession -MaximumRedirection 0
    if ($identity.accountKind -ne 'Staff' -or $identity.roles -notcontains 'Admin' -or $status.brandName -ne 'The Ripplers') {
        throw 'The authenticated session did not pass the administrator access checks.'
    }
    $verified = $true
} finally {
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($secretPointer)
    $adminSecret.Dispose()
    $body = $null
    if ($signedIn) {
        $token = Invoke-RestMethod -Uri "$ApiBase/api/v1/auth/admin/csrf" -WebSession $adminSession -MaximumRedirection 0
        $null = Invoke-RestMethod -Uri "$ApiBase/api/v1/auth/admin/logout" -Method Post -WebSession $adminSession -Headers @{ 'X-CSRF-TOKEN' = $token.token } -MaximumRedirection 0
        if ($verified) { Write-Output 'Admin access verified; session signed out.' }
        else { Write-Output 'Session signed out; administrator access verification did not complete.' }
    }
}
