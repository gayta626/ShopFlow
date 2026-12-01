param([switch]$Smoke)
$ErrorActionPreference = 'Stop'
$evaluationRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$previousKey = $env:GEMINI_API_KEY
Push-Location $evaluationRoot
try {
    if (-not $env:GEMINI_API_KEY) {
        $keyLine = Get-Content -LiteralPath (Join-Path $evaluationRoot '.env') |
            Where-Object { $_ -match '^GEMINI_API_KEY=' } | Select-Object -First 1
        if (-not $keyLine) { throw 'Missing GEMINI_API_KEY in process environment or local .env.' }
        $env:GEMINI_API_KEY = ($keyLine -split '=', 2)[1].Trim().Trim('"').Trim("'")
    }
    $evaluationArgs = @('run', '--project', 'tools/ChatEvaluation', '--', '--live')
    if ($Smoke) { $evaluationArgs += '--smoke' }
    & dotnet @evaluationArgs
    if ($LASTEXITCODE -ne 0) { throw 'Chat evaluation process failed. Check the saved report.' }
} finally {
    $env:GEMINI_API_KEY = $previousKey
    Pop-Location
}
