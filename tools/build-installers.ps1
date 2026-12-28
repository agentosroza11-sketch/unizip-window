param(
    [string]$Version = "1.2.0",
    [string[]]$Rids = @("win-x64", "win-arm64"),
    [switch]$SkipRestore
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

New-Item -ItemType Directory -Force -Path "dist" | Out-Null

$iscc = @(
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    $cmd = Get-Command iscc -ErrorAction SilentlyContinue
    if ($cmd) { $iscc = $cmd.Source }
}

$makeappx = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter makeappx.exe -ErrorAction SilentlyContinue | Where-Object { $_.FullName -like "*\x64\*" } | Select-Object -First 1
$signtool = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue | Where-Object { $_.FullName -like "*\x64\*" } | Select-Object -First 1

# Ensure dev signing cert exists for Sparse MSIX (CN=agentech)
$pfxPath = Join-Path $env:TEMP "UniZip_ReleaseCert.pfx"
$cerPath = Join-Path $root "dist\UniZip-DevCert.cer"
if ($makeappx -and $signtool) {
    $rootThumbs = (Get-ChildItem Cert:\LocalMachine\Root -ErrorAction SilentlyContinue | Where-Object { $_.Subject -eq "CN=agentech" }).Thumbprint
    $cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq "CN=agentech" -and ($rootThumbs -contains $_.Thumbprint) } | Select-Object -First 1
    if (-not $cert) { $cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq "CN=agentech" } | Select-Object -First 1 }
    if (-not $cert) {
        $cert = New-SelfSignedCertificate -Type Custom -Subject "CN=agentech" -KeyUsage DigitalSignature -FriendlyName "UniZip Dev Cert" -CertStoreLocation "Cert:\CurrentUser\My" -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}")
    }
    $secPw = ConvertTo-SecureString -String "unizip" -Force -AsPlainText
    Export-PfxCertificate -Cert $cert -FilePath $pfxPath -Password $secPw | Out-Null
    [IO.File]::WriteAllBytes($cerPath, $cert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Cert))
}

foreach ($rid in $Rids) {
    $plat = if ($rid -eq "win-arm64") { "ARM64" } else { "x64" }
    $appxArch = if ($rid -eq "win-arm64") { "arm64" } else { "x64" }
    Write-Host "=== Publishing UniZip $Version ($rid) ==="

    # 1. Ensure native ShellExtension DLL for this architecture is up to date
    $shellDll = "src\UniZip.ShellExtension\bin\$rid\UniZip.ShellExtension.dll"
    $cppSrc = "src\UniZip.ShellExtension\UniZipShellExtension.cpp"
    $needsCompile = (-not (Test-Path $shellDll)) -or ((Get-Item $cppSrc).LastWriteTimeUtc -gt (Get-Item $shellDll).LastWriteTimeUtc)
    if ($needsCompile) {
        New-Item -ItemType Directory -Force -Path (Split-Path $shellDll) | Out-Null
        $compiler = if ($rid -eq "win-arm64") { "aarch64-w64-mingw32-clang++" }
                    elseif (Get-Command "x86_64-w64-mingw32-clang++" -ErrorAction SilentlyContinue) { "x86_64-w64-mingw32-clang++" }
                    else { "clang++" }
        if (-not (Get-Command $compiler -ErrorAction SilentlyContinue)) {
            if ($env:CI -eq "true") { throw "Required compiler '$compiler' not found for $rid" }
            Write-Warning "Compiler '$compiler' not found; skipping native ShellExtension build for $rid."
        }
        if (Get-Command $compiler -ErrorAction SilentlyContinue) {
            & $compiler -shared -O2 -std=c++17 $cppSrc src\UniZip.ShellExtension\UniZipShellExtension.def -o $shellDll -static -static-libgcc -static-libstdc++ -lole32 -lshell32 -lshlwapi -luuid
            if ($LASTEXITCODE -ne 0) { throw "Failed to compile $shellDll" }
        }
    }

    # 2. Publish self-contained single-file C# EncryptorStub for this RID
    $restoreArg = if ($SkipRestore) { "--no-restore" } else { "" }
    Remove-Item -Recurse -Force "src\UniZip.App\Assets\Stubs" -ErrorAction SilentlyContinue
    $stubArgs = @(
        "publish", "src\UniZip.EncryptorStub\UniZip.EncryptorStub.csproj",
        "-c", "Release", "-r", $rid, "-p:Platform=$plat",
        "--self-contained", "true", "-p:PublishSingleFile=true",
        "-p:IncludeNativeLibrariesForSelfExtract=true", "-p:EnableCompressionInSingleFile=true",
        "-p:DebugType=None", "-p:UseSharedCompilation=false", "-m:1",
        "-o", "src\UniZip.App\Assets\Stubs"
    )
    if ($SkipRestore) { $stubArgs += "--no-restore" }
    & dotnet @stubArgs
    if ($LASTEXITCODE -ne 0) { throw "Failed to publish UniZip.EncryptorStub ($rid)" }

    # 3. Publish self-contained WinUI 3 UniZip.App for this RID
    $outDir = "out\$rid"
    Remove-Item -Recurse -Force $outDir -ErrorAction SilentlyContinue
    $appArgs = @(
        "publish", "src\UniZip.App\UniZip.App.csproj",
        "-c", "Release", "-r", $rid, "-p:Platform=$plat",
        "--self-contained", "true", "-p:UseSharedCompilation=false", "-m:1",
        "-o", $outDir
    )
    if ($SkipRestore) { $appArgs += "--no-restore" }
    & dotnet @appArgs
    if ($LASTEXITCODE -ne 0) { throw "Failed to publish UniZip.App ($rid)" }

    if (Test-Path $shellDll) {
        Copy-Item $shellDll (Join-Path $outDir "UniZip.ShellExtension.dll") -Force
    }

    # 4. Pack & Sign Windows 11 Sparse MSIX Package for this architecture
    if ($makeappx -and $signtool -and (Test-Path $pfxPath)) {
        $stage = Join-Path $env:TEMP "UniZip_Sparse_$rid"
        Remove-Item -Recurse -Force $stage -ErrorAction SilentlyContinue
        New-Item -ItemType Directory -Force -Path (Join-Path $stage "Assets") | Out-Null
        $manifestText = (Get-Content "src\UniZip.ShellExtension\AppxManifest.xml" -Raw) `
            -creplace 'ProcessorArchitecture="[^"]+"', "ProcessorArchitecture=`"$appxArch`"" `
            -creplace '(?<![A-Za-z])Version="[^"]+"', "Version=`"$Version.0`""
        [IO.File]::WriteAllText((Join-Path $stage "AppxManifest.xml"), $manifestText, (New-Object System.Text.UTF8Encoding($false)))
        Copy-Item "src\UniZip.App\Assets\UniZip.png" (Join-Path $stage "Assets\UniZip.png") -Force

        $msixPath = Join-Path $outDir "UniZip.ShellExtension.msix"
        & $makeappx.FullName pack /d $stage /p $msixPath /o /nv | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "makeappx failed for $rid" }
        & $signtool.FullName sign /fd SHA256 /f $pfxPath /p unizip $msixPath | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "signtool failed for $rid" }
        Copy-Item $cerPath (Join-Path $outDir "UniZip-DevCert.cer") -Force
        Write-Host "Packed & signed $msixPath ($appxArch)"
    }

    # 5. Create Portable ZIP
    $zipPath = "dist\UniZip-Portable-$Version-$rid.zip"
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
    Compress-Archive -Path "$outDir\*" -DestinationPath $zipPath -Force
    Write-Host "Created $zipPath"

    # 6. Compile Inno Setup Installer
    if ($iscc) {
        & $iscc "/DAppVersion=$Version" "/DArch=$rid" "/DSourceDir=..\$outDir" "installer\UniZip.iss"
        if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed for $rid" }
    } else {
        Write-Warning "Inno Setup (ISCC.exe) not found; skipped .exe installer for $rid."
    }
}

if (Test-Path "out\win-x64\Assets\Stubs\UniZip.EncryptorStub.exe") {
    New-Item -ItemType Directory -Force -Path "src\UniZip.App\Assets\Stubs" | Out-Null
    Copy-Item "out\win-x64\Assets\Stubs\UniZip.EncryptorStub.exe" "src\UniZip.App\Assets\Stubs\UniZip.EncryptorStub.exe" -Force
}
if (Test-Path $pfxPath) { Remove-Item $pfxPath -Force -ErrorAction SilentlyContinue }
Get-ChildItem "dist" | Format-Table Name, Length, LastWriteTime
