. (Join-Path $PSScriptRoot 'load-api-environment.ps1')
. (Join-Path $PSScriptRoot 'private-json.ps1')
# Complete compilation before asking for a secret; never pipe credentials into a build.
& (Join-Path $PSScriptRoot 'dotnet.ps1') build (Join-Path $projectRoot 'services/api') --configuration Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$adminEmail = Read-Host 'First administrator email'
$adminSecret = Read-Host 'Password (14+ characters, upper/lowercase, number, symbol)' -AsSecureString
$confirmation = $null
$secretPointer = [IntPtr]::Zero
$confirmationPointer = [IntPtr]::Zero
$commandExit = 1
try {
    $confirmation = Read-Host 'Confirm password' -AsSecureString
    $secretPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($adminSecret)
    $confirmationPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($confirmation)
    if ([Runtime.InteropServices.Marshal]::PtrToStringBSTR($secretPointer) -cne [Runtime.InteropServices.Marshal]::PtrToStringBSTR($confirmationPointer)) {
        throw 'Passwords do not match. No administrator was created.'
    }
    $inputJson = @{ email = $adminEmail; password = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($secretPointer) } | ConvertTo-Json -Compress
    $inputJson = ConvertTo-AsciiJsonText $inputJson
    $inputJson | & (Join-Path $PSScriptRoot 'dotnet.ps1') run --project (Join-Path $projectRoot 'services/api') --configuration Release --no-build --no-restore --no-launch-profile -- --provision-admin
    $commandExit = $LASTEXITCODE
} finally {
    if ($secretPointer -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($secretPointer) }
    if ($confirmationPointer -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($confirmationPointer) }
    $inputJson = $null
    $adminSecret.Dispose()
    if ($null -ne $confirmation) { $confirmation.Dispose() }
}
exit $commandExit
