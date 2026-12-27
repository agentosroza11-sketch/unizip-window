param(
    [string]$InstallDir = ""
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($InstallDir)) {
    $InstallDir = (Resolve-Path (Join-Path $repoRoot "src\UniZip.App\bin\x64\Debug\net10.0-windows10.0.19041.0\win-x64")).Path
}

$exePath = Join-Path $InstallDir "UniZip.App.exe"
$iconPath = Join-Path $InstallDir "Assets\UniZip.ico"
$pngPath = Join-Path $InstallDir "Assets\UniZip.png"
$dllPath = Join-Path $InstallDir "UniZip.ShellExtension.dll"

# Ensure latest ShellExtension DLL is in InstallDir
$builtDll = Join-Path $repoRoot "src\UniZip.ShellExtension\bin\win-x64\UniZip.ShellExtension.dll"
if (-not (Test-Path $builtDll)) {
    $builtDll = Join-Path $repoRoot "src\UniZip.ShellExtension\UniZip.ShellExtension.dll"
}
if (Test-Path $builtDll) {
    Copy-Item $builtDll $dllPath -Force
}

# 1. Register *.uzp File Association (Open with UniZip)
Write-Host "Registering *.uzp file association..."
New-Item -Path "HKCU:\Software\Classes\.uzp" -Force | Out-Null
Set-ItemProperty -Path "HKCU:\Software\Classes\.uzp" -Name "(Default)" -Value "UniZip.EncryptedArchive"
New-Item -Path "HKCU:\Software\Classes\UniZip.EncryptedArchive" -Force | Out-Null
Set-ItemProperty -Path "HKCU:\Software\Classes\UniZip.EncryptedArchive" -Name "(Default)" -Value "UniZip Encrypted Archive (.uzp)"
New-Item -Path "HKCU:\Software\Classes\UniZip.EncryptedArchive\DefaultIcon" -Force | Out-Null
Set-ItemProperty -Path "HKCU:\Software\Classes\UniZip.EncryptedArchive\DefaultIcon" -Name "(Default)" -Value "`"$iconPath`""
New-Item -Path "HKCU:\Software\Classes\UniZip.EncryptedArchive\shell\open\command" -Force | Out-Null
Set-ItemProperty -Path "HKCU:\Software\Classes\UniZip.EncryptedArchive\shell\open\command" -Name "(Default)" -Value "`"$exePath`" `"%1`""

# 2. Register Classic Cascading Context Menu (Normal files, Folders, and Archive files)
function Add-CascadeMenu($baseKey, $items) {
    if (Test-Path $baseKey) { Remove-Item $baseKey -Recurse -Force }
    New-Item -Path $baseKey -Force | Out-Null
    Set-ItemProperty -Path $baseKey -Name "MUIVerb" -Value "UniZip"
    Set-ItemProperty -Path $baseKey -Name "SubCommands" -Value ""
    if (Test-Path $iconPath) {
        Set-ItemProperty -Path $baseKey -Name "Icon" -Value "`"$iconPath`""
    }
    $shellKey = Join-Path $baseKey "shell"
    New-Item -Path $shellKey -Force | Out-Null
    $idx = 1
    foreach ($it in $items) {
        $sub = Join-Path $shellKey ("{0:D2}_{1}" -f $idx, $it.Id)
        New-Item -Path $sub -Force | Out-Null
        Set-ItemProperty -Path $sub -Name "MUIVerb" -Value $it.Title
        if ($it.Icon) { Set-ItemProperty -Path $sub -Name "Icon" -Value "`"$iconPath`"" }
        $cmdKey = Join-Path $sub "command"
        New-Item -Path $cmdKey -Force | Out-Null
        Set-ItemProperty -Path $cmdKey -Name "(Default)" -Value $it.Cmd
        $idx++
    }
}

$normalItems = @(
    @{ Id = "Add"; Title = "Add to archive..."; Cmd = "`"$exePath`" --compress `"%1`"" },
    @{ Id = "Add7z"; Title = "Add to 7z"; Cmd = "`"$exePath`" --quick-7z `"%1`"" },
    @{ Id = "AddZip"; Title = "Add to ZIP"; Cmd = "`"$exePath`" --quick-zip `"%1`"" },
    @{ Id = "Uzp"; Title = "Encrypt to .uzp..."; Cmd = "`"$exePath`" --compress-uzp `"%1`"" },
    @{ Id = "Exe"; Title = "Encrypt to EXE (PC-Binding)..."; Cmd = "`"$exePath`" --encrypt-exe `"%1`"" }
)

$archiveItems = @(
    @{ Id = "Open"; Title = "Open archive"; Cmd = "`"$exePath`" `"%1`"" },
    @{ Id = "Test"; Title = "Test archive"; Cmd = "`"$exePath`" --test `"%1`"" },
    @{ Id = "Extract"; Title = "Extract files..."; Cmd = "`"$exePath`" --extract `"%1`"" },
    @{ Id = "ExtractHere"; Title = "Extract Here"; Cmd = "`"$exePath`" --extract-here `"%1`"" },
    @{ Id = "ExtractFolder"; Title = "Extract to folder"; Cmd = "`"$exePath`" --extract-folder `"%1`"" },
    @{ Id = "Add"; Title = "Add to archive..."; Cmd = "`"$exePath`" --compress `"%1`"" },
    @{ Id = "Uzp"; Title = "Encrypt to .uzp..."; Cmd = "`"$exePath`" --compress-uzp `"%1`"" },
    @{ Id = "Exe"; Title = "Encrypt to EXE (PC-Binding)..."; Cmd = "`"$exePath`" --encrypt-exe `"%1`"" }
)

Write-Host "Registering Classic Explorer cascading menus..."
Add-CascadeMenu "HKCU:\Software\Classes\*\shell\UniZip" $normalItems
Add-CascadeMenu "HKCU:\Software\Classes\Directory\shell\UniZip" ($normalItems + @(@{ Id = "OpenDir"; Title = "Open in UniZip"; Cmd = "`"$exePath`" --cwd `"%1`"" }))
Add-CascadeMenu "HKCU:\Software\Classes\Directory\Background\shell\UniZip" @(@{ Id = "OpenBg"; Title = "Open Folder in UniZip"; Cmd = "`"$exePath`" --cwd `"%V`"" })

foreach ($ext in @(".zip", ".7z", ".rar", ".tar", ".gz", ".tgz", ".bz2", ".xz", ".uzp")) {
    Add-CascadeMenu "HKCU:\Software\Classes\SystemFileAssociations\$ext\shell\UniZip" $archiveItems
}

# 3. Build, Sign, and Register Windows 11 Sparse MSIX Package (App extensions -> UniZip >)
$makeappx = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter makeappx.exe -ErrorAction SilentlyContinue | Where-Object { $_.FullName -like "*\x64\*" } | Select-Object -First 1
$signtool = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue | Where-Object { $_.FullName -like "*\x64\*" } | Select-Object -First 1

if ($makeappx -and $signtool -and (Test-Path $dllPath)) {
    Write-Host "Packaging Windows 11 Sparse MSIX App Extension..."
    $stage = Join-Path $env:TEMP "UniZip_SparseStage"
    Remove-Item -Recurse -Force $stage -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force -Path (Join-Path $stage "Assets") | Out-Null
    Copy-Item (Join-Path $repoRoot "src\UniZip.ShellExtension\AppxManifest.xml") (Join-Path $stage "AppxManifest.xml") -Force
    if (Test-Path $pngPath) { Copy-Item $pngPath (Join-Path $stage "Assets\UniZip.png") -Force }

    $msixPath = Join-Path $InstallDir "UniZip.ShellExtension.msix"
    & $makeappx.FullName pack /d $stage /p $msixPath /o /nv | Out-Null

    # Create or reuse self-signed cert for CN=agentech
    $rootThumbs = (Get-ChildItem Cert:\LocalMachine\Root -ErrorAction SilentlyContinue | Where-Object { $_.Subject -eq "CN=agentech" }).Thumbprint
    $cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq "CN=agentech" -and ($rootThumbs -contains $_.Thumbprint) } | Select-Object -First 1
    if (-not $cert) { $cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq "CN=agentech" } | Select-Object -First 1 }
    if (-not $cert) {
        $cert = New-SelfSignedCertificate -Type Custom -Subject "CN=agentech" -KeyUsage DigitalSignature -FriendlyName "UniZip Dev Cert" -CertStoreLocation "Cert:\CurrentUser\My" -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}")
    }
    $pfxPath = Join-Path $env:TEMP "UniZip_DevCert.pfx"
    $cerPath = Join-Path $InstallDir "UniZip-DevCert.cer"
    $secPw = ConvertTo-SecureString -String "unizip" -Force -AsPlainText
    Export-PfxCertificate -Cert $cert -FilePath $pfxPath -Password $secPw | Out-Null
    [IO.File]::WriteAllBytes($cerPath, $cert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Cert))

    & $signtool.FullName sign /fd SHA256 /f $pfxPath /p unizip $msixPath | Out-Null
    Remove-Item $pfxPath -Force -ErrorAction SilentlyContinue

    # Trust cert in CurrentUser\TrustedPeople (and LocalMachine\Root if elevated)
    try { Import-Certificate -FilePath $cerPath -CertStoreLocation Cert:\CurrentUser\TrustedPeople | Out-Null } catch {}
    try { Import-Certificate -FilePath $cerPath -CertStoreLocation Cert:\LocalMachine\Root -ErrorAction SilentlyContinue | Out-Null } catch {}

    # Grant ALL APPLICATION PACKAGES (S-1-15-2-1) Read+Execute so Explorer's COM surrogate can load UniZip.ShellExtension.dll
    icacls $InstallDir /grant "*S-1-15-2-1:(OI)(CI)(RX)" /T /Q | Out-Null

    # Register Sparse Package
    try {
        Get-AppxPackage -Name "agentech.UniZip" -ErrorAction SilentlyContinue | Remove-AppxPackage -ErrorAction SilentlyContinue
        Add-AppxPackage -Path $msixPath -ExternalLocation $InstallDir
        Write-Host "Registered Windows 11 App Extension (agentech.UniZip)!"
    } catch {
        Write-Warning "Sparse MSIX registration requires trusting UniZip-DevCert.cer in LocalMachine\Root (run PowerShell as Administrator once): $($_.Exception.Message)"
    }
}

Write-Host "Done! *.uzp file association and File Explorer context menus are registered."
