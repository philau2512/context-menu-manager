param (
    [string]$TargetDir = "publish\ContextHub"
)

$ErrorActionPreference = "Stop"

# 1. Locate signtool.exe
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

if (-not $signtool) {
    Write-Error "signtool.exe not found in Windows SDK folders. Please ensure Windows 10/11 SDK is installed."
}

Write-Host "Using SignTool: $signtool" -ForegroundColor Cyan

# 2. Check or Create self-signed code signing certificate
$pfxPath = Join-Path $PSScriptRoot "ContextHubCert.pfx"
$password = if ($env:PFX_PASSWORD) { $env:PFX_PASSWORD } else { "contexthub123" }
$securePassword = ConvertTo-SecureString $password -AsPlainText -Force

if (-not (Test-Path $pfxPath)) {
    Write-Host "Creating new self-signed code signing certificate..." -ForegroundColor Yellow
    
    # Generate certificate in current user store
    $cert = New-SelfSignedCertificate -Type CodeSigning `
                                       -Subject "CN=ContextHub Development, O=ContextHub, C=VN" `
                                       -KeyLength 2048 `
                                       -FriendlyName "ContextHub Code Signing Cert" `
                                       -NotAfter (Get-Date).AddYears(5) `
                                       -CertStoreLocation "Cert:\CurrentUser\My"
    
    # Export as PFX
    Export-PfxCertificate -Cert $cert -FilePath $pfxPath -Password $securePassword
    Write-Host "Certificate exported to $pfxPath" -ForegroundColor Green
} else {
    Write-Host "Using existing PFX certificate: $pfxPath" -ForegroundColor Green
}

# 3. Ensure certificate is trusted (imported into Root and TrustedPublisher of LocalMachine)
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

if (-not $isAdmin) {
    Write-Host "Checking if certificate is already trusted..." -ForegroundColor Yellow
    # Check if certificate with thumbprint is in LocalMachine Root
    $certObj = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($pfxPath, $password)
    $thumbprint = $certObj.Thumbprint
    $trusted = Get-ChildItem "Cert:\LocalMachine\Root\$thumbprint" -ErrorAction SilentlyContinue

    if (-not $trusted) {
        Write-Host "Certificate is not trusted. Requesting elevation to import certificate into machine trust stores..." -ForegroundColor Yellow
        $scriptPath = $MyInvocation.MyCommand.Path
        # Launch elevated PowerShell process to import certificate
        $importCmd = @"
Import-Certificate -FilePath '$pfxPath' -CertStoreLocation 'Cert:\LocalMachine\Root'
Import-Certificate -FilePath '$pfxPath' -CertStoreLocation 'Cert:\LocalMachine\TrustedPublisher'
Write-Host 'Certificate successfully trusted.' -ForegroundColor Green
Start-Sleep -Seconds 2
"@
        Start-Process powershell -ArgumentList "-NoProfile -Command `"$importCmd`"" -Verb RunAs -Wait
    } else {
        Write-Host "Certificate is already trusted." -ForegroundColor Green
    }
} else {
    # If already running as administrator, import directly
    Write-Host "Running as administrator. Ensuring certificate is imported..." -ForegroundColor Yellow
    Import-Certificate -FilePath $pfxPath -CertStoreLocation "Cert:\LocalMachine\Root" | Out-Null
    Import-Certificate -FilePath $pfxPath -CertStoreLocation "Cert:\LocalMachine\TrustedPublisher" | Out-Null
    Write-Host "Certificate trusted." -ForegroundColor Green
}

# 4. Sign target binaries
if (Test-Path $TargetDir) {
    Write-Host "Signing binaries in $TargetDir..." -ForegroundColor Yellow
    
    # Find all executables and DLLs in the output folder
    $filesToSign = Get-ChildItem -Path $TargetDir -Include "*.exe", "*.dll" -Recurse
    
    foreach ($file in $filesToSign) {
        $filePath = $file.FullName
        Write-Host "Signing $filePath..." -ForegroundColor Gray
        & $signtool sign /fd SHA256 /f $pfxPath /p $password $filePath | Out-Null
    }
    
    Write-Host "Signing completed successfully for all files in $TargetDir." -ForegroundColor Green
} else {
    Write-Warning "Target directory $TargetDir does not exist. Skipping binary signing."
}
