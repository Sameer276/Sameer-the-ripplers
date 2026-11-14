# Non-secret regression checks. Does not create an account, generate credentials,
# accept a password, or print a request body.
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
Push-Location -LiteralPath $projectRoot
try {
    . (Join-Path $PSScriptRoot 'private-json.ps1')
    $marker = 'PUBLIC-' + [char]0x2603 + [char]0xD83C + [char]0xDF0A + ' " backslash \'
    $json = ConvertTo-AsciiJsonText (@{ marker = $marker } | ConvertTo-Json -Compress)
    if ($json.ToCharArray() | Where-Object { [int]$_ -gt 127 }) { throw 'Private JSON transport must use ASCII-safe escapes.' }
    if (($json | ConvertFrom-Json).marker -cne $marker) { throw 'Unicode JSON round trip failed.' }
    $probe = 'printfn "RIPPLERS_PUBLIC_STDIN_PROBE_OK"; exit 0;;'
    $probeOutput = $probe | & (Join-Path $PSScriptRoot 'dotnet.ps1') fsi --readline- --nologo --quiet
    if ($LASTEXITCODE -ne 0 -or @($probeOutput) -notcontains 'RIPPLERS_PUBLIC_STDIN_PROBE_OK') {
        throw 'The .NET wrapper did not forward pipeline input to the native process.'
    }
    Write-Output 'Admin script transport checks passed: native stdin forwarding and Unicode JSON round trip. No credentials used.'
} finally {
    Pop-Location
}
