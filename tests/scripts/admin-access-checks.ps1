# Control-flow tests only. No network calls, database users or valid credentials.
# Empty SecureStrings stand in for terminal input; secrets are never printed.
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$checker = Join-Path $projectRoot 'scripts/check-admin-access.ps1'
$global:RipplersAccessCheckState = [pscustomobject]@{
    Requests = (New-Object 'System.Collections.Generic.List[string]')
    FailureStep = ''
    PromptCount = 0
}

function Read-Host {
    param([string]$Prompt, [switch]$AsSecureString)
    $global:RipplersAccessCheckState.PromptCount++
    if ($AsSecureString) { return (New-Object System.Security.SecureString) }
    return ''
}
function Invoke-RestMethod {
    param([string]$Uri, [string]$Method = 'Get', $WebSession, $Headers,
        [string]$ContentType, [string]$Body, [string]$SessionVariable,
        [int]$MaximumRedirection = -1)
    if ($MaximumRedirection -ne 0) { throw 'Credential-bearing helper must reject redirects.' }
    $step = ([Uri]$Uri).Segments[-1]
    $global:RipplersAccessCheckState.Requests.Add($step)
    if ($step -eq $global:RipplersAccessCheckState.FailureStep) { throw 'Simulated transport failure.' }
    if ($SessionVariable) { Set-Variable -Scope 1 -Name $SessionVariable -Value ([pscustomobject]@{}) }
    if ($step -eq 'csrf') { return [pscustomobject]@{ token = 'test-only-token' } }
    return [pscustomobject]@{}
}
foreach ($scenario in @('success', 'login', 'me', 'status', 'logout')) {
    $global:RipplersAccessCheckState.FailureStep = if ($scenario -eq 'success') { '' } else { $scenario }
    $global:RipplersAccessCheckState.Requests.Clear()
    $output = New-Object 'System.Collections.Generic.List[object]'
    $failed = $false
    $failureMessage = ''
    try { & $checker | ForEach-Object { $output.Add($_) } } catch { $failed = $true; $failureMessage = $_.Exception.Message }
    $reportedSuccess = @($output | Where-Object { $_ -is [string] -and $_ -eq 'Admin access verified; session signed out.' }).Count -gt 0
    if ($scenario -eq 'success') {
        if ($failed -or -not $reportedSuccess -or -not $global:RipplersAccessCheckState.Requests.Contains('logout')) { throw "Successful access check did not verify and sign out: $failureMessage" }
    } else {
        if (-not $failed -or $reportedSuccess) { throw 'A failed access check reported success.' }
        if ($scenario -ne 'login' -and -not $global:RipplersAccessCheckState.Requests.Contains('logout')) { throw 'A signed-in session was not cleaned up after failure.' }
    }
    Write-Output "PASS: administrator helper $scenario flow."
}
$global:RipplersAccessCheckState.PromptCount = 0
$rejected = $false
try { & $checker -ApiBase 'http://localhost:5080' | Out-Null } catch { $rejected = $true }
if (-not $rejected -or $global:RipplersAccessCheckState.PromptCount -ne 0) { throw 'Insecure API URL must be rejected before collecting credentials.' }
Write-Output 'PASS: HTTP rejected before credential prompts.'
