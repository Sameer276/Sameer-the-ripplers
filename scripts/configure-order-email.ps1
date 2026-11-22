$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$dotnet = Join-Path $projectRoot '.tools/dotnet/dotnet.exe'
$env:DOTNET_CLI_HOME = Join-Path $projectRoot '.tools/dotnet-home'
$password = Read-Host 'Enter the Gmail App Password (hidden; do not paste it into chat)' -AsSecureString
$pointer = [IntPtr]::Zero
try {
    $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($password)
    $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer).Replace(' ', '')
    if ($plain.Length -ne 16) { throw 'Expected a 16-character Gmail App Password.' }
    $settings = @{
        'Notifications:Mode' = 'GmailSmtp'
        'Notifications:TransactionalEnabled' = 'true'
        'Notifications:OrderEmailsEnabled' = 'true'
        'Notifications:CampaignsApproved' = 'false'
        'Notifications:OrderEmailsFromUtc' = [DateTimeOffset]::UtcNow.ToString('O')
        'Notifications:OrderRecipient' = 'theripplersclothing@gmail.com'
        'Notifications:Smtp:Host' = 'smtp.gmail.com'
        'Notifications:Smtp:Port' = '587'
        'Notifications:Smtp:Username' = 'theripplersclothing@gmail.com'
        'Notifications:Smtp:Password' = $plain
    }
    # Pipe to stdin; never put the password in process arguments, history, or a workspace file.
    $settings | ConvertTo-Json -Compress | & $dotnet user-secrets set --project (Join-Path $projectRoot 'services/api') | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Unable to save backend User Secrets.' }
    Write-Host 'Gmail order email settings saved in backend User Secrets. Restart the API to load them.'
    Write-Host 'Only orders created after this configuration time are eligible. Checkout and shipping settings were not changed.'
}
finally {
    if ($pointer -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer) }
    $plain = $null; $settings = $null; $password.Dispose()
}
