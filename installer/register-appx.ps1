param(
    [ValidateSet("TrustCert", "Register", "Unregister")]
    [string]$Mode = "Register",
    [string]$InstallDir = $PSScriptRoot
)

$ErrorActionPreference = "Continue"
$logFile = Join-Path $env:TEMP "UniZip-Install-ShellExt.log"

function Write-Log([string]$msg) {
    $ts = (Get-Date).ToString("yyyy-MM-dd HH:mm:ss")
    Add-Content -Path $logFile -Value "[$ts] [$Mode] $msg" -ErrorAction SilentlyContinue
}

$InstallDir = $InstallDir.Trim().TrimEnd('\')
Write-Log "Start (InstallDir=$InstallDir)"

if ($Mode -eq "TrustCert") {
    try {
        & icacls.exe $InstallDir /grant "*S-1-15-2-1:(OI)(CI)(RX)" /T /Q | Out-Null
        Write-Log "Granted ALL APPLICATION PACKAGES (RX) on $InstallDir"
    } catch {
        Write-Log "icacls warning: $($_.Exception.Message)"
    }

    $cer = Join-Path $InstallDir "UniZip-DevCert.cer"
    if (Test-Path $cer) {
        try {
            Import-Certificate -FilePath $cer -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
            Import-Certificate -FilePath $cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
            Write-Log "Imported certificate $cer into LocalMachine\Root and TrustedPeople"
        } catch {
            Write-Log "Cert import error: $($_.Exception.Message)"
        }
    } else {
        Write-Log "Certificate not found: $cer"
    }
}
elseif ($Mode -eq "Register") {
    $msix = Join-Path $InstallDir "UniZip.ShellExtension.msix"
    if (-not (Test-Path $msix)) {
        Write-Log "MSIX not found: $msix"
        exit 1
    }

    try {
        Get-AppxPackage -Name "agentech.UniZip" -ErrorAction SilentlyContinue | Remove-AppxPackage -ErrorAction SilentlyContinue
        Add-AppxPackage -Path $msix -ExternalLocation $InstallDir -ErrorAction Stop
        $pkg = Get-AppxPackage -Name "agentech.UniZip" -ErrorAction SilentlyContinue
        Write-Log "Registered $($pkg.PackageFullName) Status=$($pkg.Status)"
    } catch {
        Write-Log "Add-AppxPackage error: $($_.Exception.Message)"
        exit 1
    }
}
elseif ($Mode -eq "Unregister") {
    try {
        Get-AppxPackage -Name "agentech.UniZip" -ErrorAction SilentlyContinue | Remove-AppxPackage -ErrorAction SilentlyContinue
        Write-Log "Unregistered agentech.UniZip"
    } catch {
        Write-Log "Unregister error: $($_.Exception.Message)"
    }
}
