$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Push-Location $Root
try {
    dotnet run --project scripts/Diff.Verify -c Release -- readme $Root
    if ($LASTEXITCODE -ne 0) { throw "README verification failed." }
} finally { Pop-Location }
