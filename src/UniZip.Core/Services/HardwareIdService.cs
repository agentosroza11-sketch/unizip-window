using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
using UniZip.Core.Models;

namespace UniZip.Core.Services;

public static class HardwareIdService
{
    public const string NonPcBindingMachineId = "UZ-ALL-COMPUTERS";

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetVolumeInformation(
        string lpRootPathName,
        StringBuilder? lpVolumeNameBuffer,
        int nVolumeNameSize,
        out uint lpVolumeSerialNumber,
        out uint lpMaximumComponentLength,
        out uint lpFileSystemFlags,
        StringBuilder? lpFileSystemNameBuffer,
        int nFileSystemNameSize);

    public static string GetMachineId(HardwareBindingFlags flags)
    {
        if (flags == HardwareBindingFlags.None)
            return NonPcBindingMachineId;

        var parts = new List<string>();

        if (flags.HasFlag(HardwareBindingFlags.SystemBios))
        {
            string biosVendor = ReadRegistryString(@"HARDWARE\DESCRIPTION\System\BIOS", "BIOSVendor");
            string biosVersion = ReadRegistryString(@"HARDWARE\DESCRIPTION\System\BIOS", "BIOSVersion");
            string boardProduct = ReadRegistryString(@"HARDWARE\DESCRIPTION\System\BIOS", "BaseBoardProduct");
            string sysProduct = ReadRegistryString(@"HARDWARE\DESCRIPTION\System\BIOS", "SystemProductName");
            string machineGuid = GetWindowsMachineGuid();
            parts.Add($"BIOS:{biosVendor}|{biosVersion}|{boardProduct}|{sysProduct}|GUID:{machineGuid}");
        }

        if (flags.HasFlag(HardwareBindingFlags.Disk))
        {
            string diskSerial = GetSystemVolumeSerial();
            parts.Add($"DISK:{diskSerial}");
        }

        if (flags.HasFlag(HardwareBindingFlags.NetworkMac))
        {
            string mac = GetPrimaryMacAddress();
            parts.Add($"MAC:{mac}");
        }

        string raw = string.Join("||", parts);
        if (string.IsNullOrWhiteSpace(raw))
            raw = $"FALLBACK:{Environment.MachineName}:{GetWindowsMachineGuid()}";

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"UNIZIP-HWID-V2|{raw}"));
        string hex = Convert.ToHexString(hash, 0, 8);
        return $"UZ-{hex[0..4]}-{hex[4..8]}-{hex[8..12]}-{hex[12..16]}";
    }

    public static string GetFileUnlockId(HardwareBindingFlags flags, string? fileScopeId)
    {
        if (flags == HardwareBindingFlags.None)
            return NonPcBindingMachineId;

        string machineId = GetMachineId(flags);
        if (string.IsNullOrWhiteSpace(fileScopeId))
            return machineId;

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"UNIZIP-FILEKEY-V1|{machineId}|{fileScopeId.Trim()}"));
        string hex = Convert.ToHexString(hash, 0, 8);
        return $"UZ-{hex[0..4]}-{hex[4..8]}-{hex[8..12]}-{hex[12..16]}";
    }

    public static string NormalizeMachineId(string? machineId)
    {
        if (string.IsNullOrWhiteSpace(machineId))
            return NonPcBindingMachineId;
        return machineId.Trim().ToUpperInvariant();
    }

    public static (string BiosSerial, string BoardSerial, string SystemUuid, string DiskSerial, string MacAddress) GetRawHardwareDetails()
    {
        return (
            $"{ReadRegistryString(@"HARDWARE\DESCRIPTION\System\BIOS", "BIOSVendor")} {ReadRegistryString(@"HARDWARE\DESCRIPTION\System\BIOS", "BIOSVersion")}".Trim(),
            ReadRegistryString(@"HARDWARE\DESCRIPTION\System\BIOS", "BaseBoardProduct"),
            GetWindowsMachineGuid(),
            GetSystemVolumeSerial(),
            GetPrimaryMacAddress()
        );
    }

    private static string ReadRegistryString(string subKeyPath, string valueName)
    {
        try
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(subKeyPath);
            return key?.GetValue(valueName)?.ToString()?.Trim() ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string GetSystemVolumeSerial()
    {
        try
        {
            string sysRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";
            if (GetVolumeInformation(sysRoot, null, 0, out uint serial, out _, out _, null, 0))
                return serial.ToString("X8");
        }
        catch
        {
            // Fall back safely
        }
        return Environment.MachineName;
    }

    private static string GetPrimaryMacAddress()
    {
        try
        {
            var nic = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                            n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                .OrderByDescending(n => n.OperationalStatus == OperationalStatus.Up)
                .FirstOrDefault(n => n.GetPhysicalAddress().GetAddressBytes().Length > 0);

            if (nic != null)
                return BitConverter.ToString(nic.GetPhysicalAddress().GetAddressBytes());
        }
        catch
        {
        }
        return string.Empty;
    }

    private static string GetWindowsMachineGuid()
    {
        string guid = ReadRegistryString(@"SOFTWARE\Microsoft\Cryptography", "MachineGuid");
        return string.IsNullOrWhiteSpace(guid) ? Environment.MachineName : guid;
    }
}
