$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repoRoot "VPVIP.slnx"
$csproj = Join-Path $repoRoot "src\VPVIP\VPVIP.csproj"
$publishDir = Join-Path $repoRoot "publish\VPVIP-win-x64"
$issPath = Join-Path $PSScriptRoot "VPVIP.iss"

Write-Host "1/3 Running unit tests..."
dotnet test $solution
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "2/3 Publishing self-contained win-x64 build..."
dotnet publish $csproj -c Release -r win-x64 --self-contained true -o $publishDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "3/3 Locating Inno Setup Compiler (ISCC.exe)..."
$isccPaths = @(
    "${env:LOCALAPPDATA}\Programs\Inno Setup 7\ISCC.exe",
    "${env:ProgramFiles}\Inno Setup 7\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe",
    "${env:LOCALAPPDATA}\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles}\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 5\ISCC.exe"
)
$iscc = $isccPaths | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    $cmd = Get-Command iscc -ErrorAction SilentlyContinue
    if ($cmd) { $iscc = $cmd.Source }
}

if (-not $iscc) {
    Write-Error "Inno Setup 6 (ISCC.exe) was not found. Install it via: winget install JRSoftware.InnoSetup"
    exit 1
}

& $iscc $issPath
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Installer created: $(Join-Path $repoRoot 'publish\VPVIP-Setup.exe')"
