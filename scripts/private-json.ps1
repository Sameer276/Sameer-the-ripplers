# JSON remains semantically identical while its transport uses ASCII only. This
# avoids Windows PowerShell/native console code-page changes corrupting Unicode
# credential characters. Never write the returned value to logs or a file.
function ConvertTo-AsciiJsonText([string]$Json) {
    [System.Text.RegularExpressions.Regex]::Replace($Json, '[^\x00-\x7F]',
        [System.Text.RegularExpressions.MatchEvaluator] { param($match) '\u{0:x4}' -f [int][char]$match.Value })
}
