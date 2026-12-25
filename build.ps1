[CmdletBinding()]
param([switch]$SkipChecks)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    if (-not $SkipChecks) {
        dotnet run --project tests/Bellfall.Tests.csproj -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Logic checks failed.' }
    }
    dotnet publish src/Bellfall.csproj -c Release -p:PublishProfile=Portable -o dist
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
    $exe = Join-Path $PSScriptRoot 'dist\Bellfall.exe'
    if (-not $SkipChecks) {
        $check = Start-Process -FilePath $exe -WorkingDirectory $PSScriptRoot -WindowStyle Hidden -ArgumentList '--verify .tmp/release' -PassThru -Wait
        Get-Content -LiteralPath '.tmp/release/verification.txt' -Encoding UTF8
        if ($check.ExitCode -ne 0) { throw 'Release walkthrough failed.' }
    }
    Get-Item -LiteralPath $exe | Select-Object FullName, Length, LastWriteTime
} finally {
    Pop-Location
}
