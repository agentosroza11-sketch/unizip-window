$keys = @(
    "HKCU:\Software\Classes\.uzp",
    "HKCU:\Software\Classes\UniZip.EncryptedArchive",
    "HKCU:\Software\Classes\*\shell\UniZip",
    "HKCU:\Software\Classes\Directory\shell\UniZip",
    "HKCU:\Software\Classes\Directory\Background\shell\UniZip"
)
foreach ($ext in @(".zip", ".7z", ".rar", ".tar", ".gz", ".tgz", ".bz2", ".xz", ".uzp")) {
    $keys += "HKCU:\Software\Classes\SystemFileAssociations\$ext\shell\UniZip"
}

foreach ($k in $keys) {
    if (Test-Path $k) { Remove-Item -Path $k -Recurse -Force }
}

Get-AppxPackage -Name "Agentech.UniZip" -ErrorAction SilentlyContinue | Remove-AppxPackage -ErrorAction SilentlyContinue
Write-Host "Removed UniZip File Explorer context menus, *.uzp association, and Windows 11 App Extension."
