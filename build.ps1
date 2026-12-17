# Builds dist\M3MARSetup.exe (all-in-one Administrator Setup Wizard + Desktop Command Center + Uninstaller,
# embedding native Rust M3MARCore.exe, multi-version C# Revit 2020-2026 Add-in payloads for net48 + net8.0-windows,
# icons, and offline bilingual guide) plus standalone dist\M3MARCore.exe and dist\SHA256SUMS.txt.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$localNuget = Join-Path $env:USERPROFILE ".nuget\packages"

Write-Host "[1/5] Generating M3MAR Keystone Arch SDF logo assets..." -ForegroundColor Cyan
python tools\make_logo.py
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "[2/5] Building native Rust M3MARCore.exe (release)..." -ForegroundColor Cyan
cargo build --release --workspace
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "[3/5] Building C# M3MAR.RevitAddin (Revit 2020-2024 net48 + Revit 2025-2026 net8.0-windows)..." -ForegroundColor Cyan
if ((-not $env:GITHUB_ACTIONS) -and (Test-Path $localNuget)) {
    dotnet build revit-addin\M3MAR.RevitAddin.csproj -c Release --source $localNuget
} else {
    dotnet build revit-addin\M3MAR.RevitAddin.csproj -c Release
}
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$payloadOut = "build\addin-payloads"
New-Item -ItemType Directory -Force $payloadOut | Out-Null

$zip48 = Join-Path $payloadOut "m3mar-addin-net48.zip"
$zip8  = Join-Path $payloadOut "m3mar-addin-net8.zip"
if (Test-Path $zip48) { Remove-Item -Force $zip48 }
if (Test-Path $zip8)  { Remove-Item -Force $zip8 }

# Bundle ONLY the runtime add-in files (never stub RevitAPI.dll / RevitAPIUI.dll!)
$net48Files = Get-ChildItem "revit-addin\bin\Release\net48\M3MAR.RevitAddin.*" | Where-Object { $_.Extension -in ".dll", ".pdb" }
$net8Files  = Get-ChildItem "revit-addin\bin\Release\net8.0-windows\M3MAR.RevitAddin.*" | Where-Object { $_.Extension -in ".dll", ".pdb", ".deps.json" }
Compress-Archive -Path $net48Files.FullName -DestinationPath $zip48 -Force
Compress-Archive -Path $net8Files.FullName  -DestinationPath $zip8  -Force

Write-Host "[4/5] Publishing self-contained all-in-one M3MARSetup.exe..." -ForegroundColor Cyan
if ((-not $env:GITHUB_ACTIONS) -and (Test-Path (Join-Path $localNuget "microsoft.windowsdesktop.app.runtime.win-x64"))) {
    dotnet publish src\M3MAR\M3MAR.csproj -c Release -o build\publish --source $localNuget
} else {
    dotnet publish src\M3MAR\M3MAR.csproj -c Release -o build\publish
}
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "[5/5] Staging dist\M3MARSetup.exe, dist\M3MARCore.exe & SHA256SUMS.txt..." -ForegroundColor Cyan
New-Item -ItemType Directory -Force dist | Out-Null
if (Test-Path dist\M3MAR.exe) { Remove-Item -Force dist\M3MAR.exe }
Copy-Item build\publish\M3MAR.exe dist\M3MARSetup.exe -Force
Copy-Item target\release\M3MARCore.exe dist\M3MARCore.exe -Force

$hSetup = (Get-FileHash dist\M3MARSetup.exe -Algorithm SHA256).Hash
$hCore  = (Get-FileHash dist\M3MARCore.exe -Algorithm SHA256).Hash
@(
    "$hSetup  M3MARSetup.exe"
    "$hCore  M3MARCore.exe"
) | Set-Content dist\SHA256SUMS.txt -Encoding ASCII

$mbSetup = [math]::Round((Get-Item dist\M3MARSetup.exe).Length / 1MB, 1)
$mbCore  = [math]::Round((Get-Item dist\M3MARCore.exe).Length / 1MB, 2)
Write-Host ""
Write-Host "Build complete:" -ForegroundColor Green
Write-Host "  dist\M3MARSetup.exe  ($mbSetup MB)  [Administrator Setup + Installed App + Uninstaller + Rust Core + Revit 2020-2026 Add-ins + Guide]" -ForegroundColor Green
Write-Host "  dist\M3MARCore.exe   ($mbCore MB)  [Standalone native Rust MCP Server / Scanner / Amirify Fusion / Tray Bridge]" -ForegroundColor Green
