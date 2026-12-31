param(
    [string]$Version = "",
    [ValidateSet("x64", "arm64", "both", "all")]
    [string]$Arch = "all",
    [switch]$SkipTests,
    [switch]$SkipRestore,
    [switch]$SkipPublish,
    [switch]$SkipZip
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
$root = $PSScriptRoot
Set-Location $root

# Auto-resolve version from UniZip.App.csproj if not explicitly provided
if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml]$proj = Get-Content "src\UniZip.App\UniZip.App.csproj"
    $Version = ($proj.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1)
    $Version = "$Version".Trim()
    if ([string]::IsNullOrWhiteSpace($Version)) { $Version = "1.5.0" }
}

$rids = switch ($Arch) {
    "x64"   { @("win-x64") }
    "arm64" { @("win-arm64") }
    default { @("win-x64", "win-arm64") }
}
$buildPerArchInstallers = ($Arch -in @("x64", "arm64", "all"))
$buildCombinedInstaller = ($Arch -in @("both", "all"))

Write-Host "=== UniZip Build Pipeline (v$Version | Arch=$Arch) ==="

# 0. Optional unit tests
if (-not $SkipTests) {
    Write-Host "=== Running UniZip Unit Tests ==="
    $testArgs = @(
        "test", "tests\UniZip.Tests\UniZip.Tests.csproj",
        "-p:Platform=x64", "-p:UseSharedCompilation=false", "-m:1",
        "--filter", "FullyQualifiedName!~RealSingleFileStub"
    )
    if ($SkipRestore) { $testArgs += "--no-restore" }
    & dotnet @testArgs
    if ($LASTEXITCODE -ne 0) { throw "Unit tests failed" }
}

New-Item -ItemType Directory -Force -Path "dist" | Out-Null

# Locate Inno Setup (ISCC.exe)
$iscc = @(
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe",
    "C:\Program Files (x86)\Inno Setup 7\ISCC.exe",
    "C:\Program Files\Inno Setup 7\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe",
    "$env:USERPROFILE\scoop\shims\iscc.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    $cmd = Get-Command iscc -ErrorAction SilentlyContinue
    if ($cmd) { $iscc = $cmd.Source }
}

# Locate makeappx.exe and signtool.exe (Windows Kits or NuGet SDK BuildTools)
function Find-SdkTool([string]$toolName) {
    $cmd = Get-Command $toolName -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }

    $kitTool = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter $toolName -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -like "*\x64\*" } |
        Sort-Object FullName -Descending |
        Select-Object -First 1
    if ($kitTool) { return $kitTool.FullName }

    $nugetRoot = Join-Path $env:USERPROFILE ".nuget\packages\microsoft.windows.sdk.buildtools"
    if (Test-Path $nugetRoot) {
        $nugetTool = Get-ChildItem $nugetRoot -Recurse -Filter $toolName -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -like "*\x64\*" } |
            Sort-Object FullName -Descending |
            Select-Object -First 1
        if ($nugetTool) { return $nugetTool.FullName }
    }
    return $null
}

$makeappx = Find-SdkTool "makeappx.exe"
$signtool = Find-SdkTool "signtool.exe"

# Ensure dev signing cert exists for Sparse MSIX (CN=agentech) using pure .NET X509 APIs
$pfxPath = Join-Path $env:TEMP "UniZip_ReleaseCert.pfx"
$cerPath = Join-Path $root "dist\UniZip-DevCert.cer"
if ($makeappx -and $signtool) {
    try {
        $cert = $null
        $rootThumbs = @()
        try {
            $rootStore = New-Object System.Security.Cryptography.X509Certificates.X509Store("Root", "LocalMachine")
            $rootStore.Open([System.Security.Cryptography.X509Certificates.OpenFlags]::ReadOnly)
            $rootThumbs = @($rootStore.Certificates | Where-Object { $_.Subject -eq "CN=agentech" } | ForEach-Object { $_.Thumbprint })
            $rootStore.Close()
        } catch { }

        try {
            $myStore = New-Object System.Security.Cryptography.X509Certificates.X509Store("My", "CurrentUser")
            $myStore.Open([System.Security.Cryptography.X509Certificates.OpenFlags]::ReadOnly)
            $candidates = @($myStore.Certificates | Where-Object { $_.Subject -eq "CN=agentech" -and $_.HasPrivateKey -and $_.NotAfter -gt [DateTime]::Now })
            $cert = $candidates | Where-Object { $rootThumbs -contains $_.Thumbprint } | Select-Object -First 1
            if (-not $cert) { $cert = $candidates | Select-Object -First 1 }
            $myStore.Close()
        } catch { }

        if (-not $cert) {
            $rsa = [System.Security.Cryptography.RSA]::Create(2048)
            $req = [System.Security.Cryptography.X509Certificates.CertificateRequest]::new(
                "CN=agentech",
                $rsa,
                [System.Security.Cryptography.HashAlgorithmName]::SHA256,
                [System.Security.Cryptography.RSASignaturePadding]::Pkcs1
            )
            $oidCol = [System.Security.Cryptography.OidCollection]::new()
            [void]$oidCol.Add([System.Security.Cryptography.Oid]::new("1.3.6.1.5.5.7.3.3"))
            $req.CertificateExtensions.Add([System.Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($false, $false, 0, $true))
            $req.CertificateExtensions.Add([System.Security.Cryptography.X509Certificates.X509KeyUsageExtension]::new([System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::DigitalSignature, $true))
            $req.CertificateExtensions.Add([System.Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]::new($oidCol, $true))
            $cert = $req.CreateSelfSigned([DateTimeOffset]::UtcNow.AddDays(-1), [DateTimeOffset]::UtcNow.AddYears(10))
            $cert.FriendlyName = "UniZip Dev Cert"
            try {
                $myStoreW = New-Object System.Security.Cryptography.X509Certificates.X509Store("My", "CurrentUser")
                $myStoreW.Open([System.Security.Cryptography.X509Certificates.OpenFlags]::ReadWrite)
                $myStoreW.Add($cert)
                $myStoreW.Close()
            } catch { }
        }

        [IO.File]::WriteAllBytes($pfxPath, $cert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Pfx, "unizip"))
        [IO.File]::WriteAllBytes($cerPath, $cert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Cert))
        Write-Host "Using MSIX signing certificate: $($cert.Thumbprint)"
    } catch {
        Write-Warning "Could not prepare MSIX dev signing certificate: $($_.Exception.Message)"
    }
}

foreach ($rid in $rids) {
    $plat = if ($rid -eq "win-arm64") { "ARM64" } else { "x64" }
    $appxArch = if ($rid -eq "win-arm64") { "arm64" } else { "x64" }
    Write-Host "=== Publishing UniZip $Version ($rid) ==="

    $outDir = "out\$rid"
    $shellDll = "src\UniZip.ShellExtension\bin\$rid\UniZip.ShellExtension.dll"

    if (-not $SkipPublish) {
        # 1. Ensure native ShellExtension DLL for this architecture is up to date
        $cppSrc = "src\UniZip.ShellExtension\UniZipShellExtension.cpp"
        $defSrc = "src\UniZip.ShellExtension\UniZipShellExtension.def"
        $needsCompile = (-not (Test-Path $shellDll)) `
            -or ((Get-Item $cppSrc).LastWriteTimeUtc -gt (Get-Item $shellDll).LastWriteTimeUtc) `
            -or ((Get-Item $defSrc).LastWriteTimeUtc -gt (Get-Item $shellDll).LastWriteTimeUtc)

        if ($needsCompile) {
            New-Item -ItemType Directory -Force -Path (Split-Path $shellDll) | Out-Null
            $compiler = if ($rid -eq "win-arm64") { "aarch64-w64-mingw32-clang++" }
                        elseif (Get-Command "x86_64-w64-mingw32-clang++" -ErrorAction SilentlyContinue) { "x86_64-w64-mingw32-clang++" }
                        else { "clang++" }
            if (-not (Get-Command $compiler -ErrorAction SilentlyContinue)) {
                if ($env:CI -eq "true") { throw "Required compiler '$compiler' not found for $rid" }
                Write-Warning "Compiler '$compiler' not found; skipping native ShellExtension build for $rid."
            } else {
                Write-Host "Compiling $shellDll with $compiler..."
                & $compiler -shared -O2 -std=c++17 $cppSrc $defSrc -o $shellDll -static -static-libgcc -static-libstdc++ -lole32 -lshell32 -lshlwapi -luuid
                if ($LASTEXITCODE -ne 0) { throw "Failed to compile $shellDll" }
            }
        }

        # 2. Publish self-contained single-file C# EncryptorStub for this RID
        Remove-Item -Recurse -Force "src\UniZip.App\Assets\Stubs" -ErrorAction SilentlyContinue
        $stubArgs = @(
            "publish", "src\UniZip.EncryptorStub\UniZip.EncryptorStub.csproj",
            "-c", "Release", "-r", $rid, "-p:Platform=$plat", "-p:Version=$Version",
            "--self-contained", "true", "-p:PublishSingleFile=true",
            "-p:IncludeNativeLibrariesForSelfExtract=true", "-p:EnableCompressionInSingleFile=true",
            "-p:DebugType=None", "-p:UseSharedCompilation=false", "-m:1",
            "-o", "src\UniZip.App\Assets\Stubs"
        )
        if ($SkipRestore) { $stubArgs += "--no-restore" }
        & dotnet @stubArgs
        if ($LASTEXITCODE -ne 0) { throw "Failed to publish UniZip.EncryptorStub ($rid)" }

        # 3. Publish self-contained WinUI 3 UniZip.App for this RID
        Remove-Item -Recurse -Force $outDir -ErrorAction SilentlyContinue
        $appArgs = @(
            "publish", "src\UniZip.App\UniZip.App.csproj",
            "-c", "Release", "-r", $rid, "-p:Platform=$plat", "-p:Version=$Version",
            "--self-contained", "true", "-p:UseSharedCompilation=false", "-m:1",
            "-o", $outDir
        )
        if ($SkipRestore) { $appArgs += "--no-restore" }
        & dotnet @appArgs
        if ($LASTEXITCODE -ne 0) { throw "Failed to publish UniZip.App ($rid)" }

        if (Test-Path $shellDll) {
            Copy-Item $shellDll (Join-Path $outDir "UniZip.ShellExtension.dll") -Force
        }
    } elseif (-not (Test-Path (Join-Path $outDir "UniZip.App.exe"))) {
        throw "SkipPublish specified, but $outDir\UniZip.App.exe does not exist."
    }

    # 4. Pack & Sign Windows 11 Sparse MSIX Package for this architecture
    if ($makeappx -and $signtool -and (Test-Path $pfxPath)) {
        $stage = Join-Path $env:TEMP "UniZip_Sparse_$rid"
        Remove-Item -Recurse -Force $stage -ErrorAction SilentlyContinue
        New-Item -ItemType Directory -Force -Path (Join-Path $stage "Assets") | Out-Null
        $verParts = @($Version.Split('.') | Where-Object { $_ -match '^\d+$' })
        while ($verParts.Count -lt 4) { $verParts += "0" }
        $appxVersion = ($verParts[0..3] -join ".")
        $manifestText = (Get-Content "src\UniZip.ShellExtension\AppxManifest.xml" -Raw) `
            -creplace 'ProcessorArchitecture="[^"]+"', "ProcessorArchitecture=`"$appxArch`"" `
            -creplace '(?<![A-Za-z])Version="[^"]+"', "Version=`"$appxVersion`""
        [IO.File]::WriteAllText((Join-Path $stage "AppxManifest.xml"), $manifestText, (New-Object System.Text.UTF8Encoding($false)))
        Copy-Item "src\UniZip.App\Assets\UniZip.png" (Join-Path $stage "Assets\UniZip.png") -Force

        $msixPath = Join-Path $outDir "UniZip.ShellExtension.msix"
        & $makeappx pack /d $stage /p $msixPath /o /nv | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "makeappx failed for $rid" }
        & $signtool sign /fd SHA256 /f $pfxPath /p unizip $msixPath | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "signtool failed for $rid" }
        Copy-Item $cerPath (Join-Path $outDir "UniZip-DevCert.cer") -Force
        Write-Host "Packed & signed $msixPath ($appxArch)"
    }

    # 5. Create Portable ZIP
    if (-not $SkipZip) {
        $zipPath = "dist\UniZip-Portable-$Version-$rid.zip"
        if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
        Compress-Archive -Path "$outDir\*" -DestinationPath $zipPath -Force
        Write-Host "Created $zipPath"
    }

    # 6. Compile per-architecture Inno Setup Installer
    if ($buildPerArchInstallers) {
        if ($iscc) {
            Write-Host "=== Compiling Inno Setup Installer ($rid) ==="
            & $iscc "-DAppVersion=$Version" "-DArch=$rid" "-DSourceDir=..\$outDir" "installer\UniZip.iss"
            if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed for $rid" }
        } else {
            Write-Warning "Inno Setup (ISCC.exe) not found; skipped .exe installer for $rid."
        }
    }
}

# 7. Compile Universal Combined (x64 + ARM64) Installer
if ($buildCombinedInstaller) {
    if ($iscc) {
        if ((Test-Path "out\win-x64\UniZip.App.exe") -and (Test-Path "out\win-arm64\UniZip.App.exe")) {
            Write-Host "=== Compiling Universal Combined Installer (win-x64-arm64) ==="
            & $iscc "-DAppVersion=$Version" "-DArch=win-x64-arm64" "-DSourceDirX64=..\out\win-x64" "-DSourceDirArm64=..\out\win-arm64" "installer\UniZip.iss"
            if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed for win-x64-arm64" }
        } else {
            throw "Both out\win-x64 and out\win-arm64 must exist to build the combined win-x64-arm64 installer."
        }
    } else {
        Write-Warning "Inno Setup (ISCC.exe) not found; skipped combined win-x64-arm64 .exe installer."
    }
}

# Restore x64 stub into source Assets so local Debug builds & RealSingleFileStub tests work
if (Test-Path "out\win-x64\Assets\Stubs\UniZip.EncryptorStub.exe") {
    New-Item -ItemType Directory -Force -Path "src\UniZip.App\Assets\Stubs" | Out-Null
    Copy-Item "out\win-x64\Assets\Stubs\UniZip.EncryptorStub.exe" "src\UniZip.App\Assets\Stubs\UniZip.EncryptorStub.exe" -Force
}
if (Test-Path $pfxPath) { Remove-Item $pfxPath -Force -ErrorAction SilentlyContinue }

Write-Host ""
Write-Host "=== Build Artifacts in dist\ ==="
Get-ChildItem "dist" | Sort-Object Name | Format-Table Name, @{Label="SizeMB"; Expression={"{0:N2}" -f ($_.Length / 1MB)}}, LastWriteTime -AutoSize
