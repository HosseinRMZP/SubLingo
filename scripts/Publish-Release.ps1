param(
    [string]$Version = "0.3.0",
    [switch]$SkipRestore
)

$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $PSScriptRoot
$publishDirectory = Join-Path $projectRoot "artifacts\release\App"
$installerDirectory = Join-Path $projectRoot "artifacts\installer"
$zipPath = Join-Path $installerDirectory "SubLingo-Portable-$Version-win-x64.zip"

Push-Location $projectRoot
try {
    if (-not $SkipRestore) { dotnet restore SubLingo.slnx }
    dotnet build SubLingo.slnx -c Release --no-restore
    dotnet test SubLingo.slnx -c Release --no-build --no-restore
    dotnet publish src\SubLingo.App\SubLingo.App.csproj -c Release --no-build --no-restore -o $publishDirectory
    Get-ChildItem -LiteralPath $publishDirectory -Filter "*.pdb" -File | Remove-Item -Force

    New-Item -ItemType Directory -Force -Path $installerDirectory | Out-Null
    Copy-Item README.md (Join-Path $publishDirectory "README.md") -Force
    if (Test-Path $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
    Compress-Archive -Path (Join-Path $publishDirectory "*") -DestinationPath $zipPath -CompressionLevel Optimal

    $compilerCandidates = @(
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
    )
    $compiler = $compilerCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if ($compiler) {
        & $compiler installer\SubLingo.iss
    } else {
        Write-Warning "Inno Setup 6 was not found. Portable ZIP was created; installer was skipped."
    }
} finally {
    Pop-Location
}
