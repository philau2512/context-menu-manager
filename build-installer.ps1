# ContextHub Orchestrator Script for Building and Signing the Installer
$ErrorActionPreference = "Stop"

Write-Host "==============================================" -ForegroundColor Cyan
Write-Host "          ContextHub Installer Builder         " -ForegroundColor Cyan
Write-Host "==============================================" -ForegroundColor Cyan

$publishDir = Join-Path $PSScriptRoot "publish\ContextHub"
$installerOutDir = Join-Path $PSScriptRoot "publish\Installer"

# 1. Clean old publish directories
if (Test-Path $publishDir) {
    Write-Host "Cleaning existing publish directory..." -ForegroundColor Yellow
    Remove-Item $publishDir -Recurse -Force | Out-Null
}
if (Test-Path $installerOutDir) {
    Write-Host "Cleaning existing installer directory..." -ForegroundColor Yellow
    Remove-Item $installerOutDir -Recurse -Force | Out-Null
}

# 2. Ensure Inno Setup is installed
$iscc = $null
$isccPaths = @(
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe",
    "C:\Program Files (x86)\Inno Setup 7\ISCC.exe",
    "C:\Program Files\Inno Setup 7\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe"
)

foreach ($path in $isccPaths) {
    if (Test-Path $path) {
        $iscc = $path
        break
    }
}

if (-not $iscc) {
    Write-Host "Inno Setup compiler (ISCC.exe) not found. Installing via winget..." -ForegroundColor Yellow
    # Run winget to install Inno Setup
    Start-Process winget -ArgumentList "install JRSoftware.InnoSetup --silent --accept-source-agreements --accept-package-agreements" -Wait -NoNewWindow
    
    # Re-check paths after install
    foreach ($path in $isccPaths) {
        if (Test-Path $path) {
            $iscc = $path
            break
        }
    }
    
    if (-not $iscc) {
        Write-Error "Failed to locate Inno Setup after installation. Please install it manually or check PATH."
    }
}

Write-Host "Using Inno Setup Compiler: $iscc" -ForegroundColor Green

# 3. Publish ContextHub.App (self-contained, win-x64, unpackaged)
Write-Host "Publishing ContextHub.App..." -ForegroundColor Yellow
dotnet publish src\ContextHub.App\ContextHub.App.csproj `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -o $publishDir `
    -p:PublishReadyToRun=false `
    -p:WindowsAppSDKSelfContained=true

# 4. Publish ContextHub.ElevatedHelper (self-contained, win-x64)
Write-Host "Publishing ContextHub.ElevatedHelper..." -ForegroundColor Yellow
dotnet publish src\ContextHub.ElevatedHelper\ContextHub.ElevatedHelper.csproj `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -o $publishDir `
    -p:PublishReadyToRun=false

# 5. Sign all published binaries
Write-Host "Running Code Signing on published binaries..." -ForegroundColor Yellow
& (Join-Path $PSScriptRoot "sign-binaries.ps1") -TargetDir $publishDir

# 6. Compile Inno Setup Installer
Write-Host "Compiling Inno Setup Installer..." -ForegroundColor Yellow
$issScript = Join-Path $PSScriptRoot "installer.iss"
& $iscc $issScript

$setupExe = Join-Path $installerOutDir "ContextHubSetup.exe"
if (-not (Test-Path $setupExe)) {
    Write-Error "Installer executable not generated at $setupExe"
}

# 7. Sign the final installer itself
Write-Host "Signing final installer executable..." -ForegroundColor Yellow
$signtoolPaths = @(
    "C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\signtool.exe",
    "C:\Program Files (x86)\Windows Kits\10\bin\*\x64\signtool.exe"
)

$signtool = $null
foreach ($path in $signtoolPaths) {
    $resolved = Resolve-Path $path -ErrorAction SilentlyContinue
    if ($resolved) {
        $signtool = $resolved.Path
        break
    }
}

if ($signtool) {
    $pfx = Join-Path $PSScriptRoot "ContextHubCert.pfx"
    & $signtool sign /fd SHA256 /f $pfx /p "contexthub123" $setupExe | Out-Null
    Write-Host "Successfully signed installer: $setupExe" -ForegroundColor Green
} else {
    Write-Warning "signtool.exe not found. Installer created but unsigned."
}

Write-Host "==============================================" -ForegroundColor Green
Write-Host "Build complete! Installer generated at:" -ForegroundColor Green
Write-Host "  $setupExe" -ForegroundColor Green
Write-Host "==============================================" -ForegroundColor Green
