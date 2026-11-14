# Uses the workspace SDK when available; otherwise uses an installed compatible SDK.
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$env:DOTNET_CLI_HOME = Join-Path $projectRoot '.tools/dotnet-home'
$env:NUGET_PACKAGES = Join-Path $projectRoot '.tools/nuget'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$localSdk = Join-Path $projectRoot '.tools/dotnet/dotnet.exe'
$sdkExecutable = if (Test-Path -LiteralPath $localSdk) { $localSdk } else { 'dotnet' }
# A script invoked in a PowerShell pipeline does not automatically forward
# $input to a nested native executable. Provisioning relies on this private stdin
# path; never move credentials to command arguments, a file, or diagnostic output.
if ($MyInvocation.ExpectingInput) {
    $previousEncoding = $OutputEncoding
    try {
        $OutputEncoding = New-Object System.Text.UTF8Encoding($false)
        if ($args -contains '--provision-admin') {
            . (Join-Path $PSScriptRoot 'private-json.ps1')
            $input | ForEach-Object { ConvertTo-AsciiJsonText ([string]$_) } | & $sdkExecutable @args
        } else {
            $input | & $sdkExecutable @args
        }
        $sdkExitCode = $LASTEXITCODE
    } finally {
        $OutputEncoding = $previousEncoding
    }
} else {
    & $sdkExecutable @args
    $sdkExitCode = $LASTEXITCODE
}
exit $sdkExitCode
