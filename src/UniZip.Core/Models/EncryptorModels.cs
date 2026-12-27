namespace UniZip.Core.Models;

[Flags]
public enum HardwareBindingFlags
{
    None = 0,
    SystemBios = 1,
    Disk = 2,
    NetworkMac = 4
}

public enum EncryptionMode
{
    NonPcBinding = 0,
    PcBinding = 1,
    FileToExeNoPassword = 2,
    OneTimeSameKeyProductId = 3
}

public sealed class UniversalEncryptOptions
{
    public List<string> InputFiles { get; set; } = [];
    public string OutputExePath { get; set; } = string.Empty;
    public string EncryptionKey { get; set; } = string.Empty;
    public string ProductId { get; set; } = string.Empty;
    public bool BackupOriginalAsBak { get; set; } = true;
    public EncryptionMode Mode { get; set; } = EncryptionMode.PcBinding;
    public HardwareBindingFlags BindingFlags { get; set; } = HardwareBindingFlags.SystemBios | HardwareBindingFlags.Disk;
    public string? CustomIconPath { get; set; }
    public string DialogTitle { get; set; } = "UniZip Protected Package";
    public string DialogHint { get; set; } = "Send your Machine ID to the file owner to obtain your Open Password.";
}

public sealed class OpenPasswordOptions
{
    public string EncryptionKey { get; set; } = string.Empty;
    public string MachineId { get; set; } = string.Empty;
    public bool EnableExpiryOrLimit { get; set; }
    public ushort MaxOpenCount { get; set; }
    public DateTime? ExpiryUtc { get; set; }
}

public sealed class UfeFileMetadata
{
    public string RelativePath { get; set; } = string.Empty;
    public long OriginalSize { get; set; }
}

public sealed class UfePackageHeader
{
    public int Version { get; set; } = 1;
    public string PackageId { get; set; } = Guid.NewGuid().ToString("N");
    public EncryptionMode Mode { get; set; }
    public HardwareBindingFlags BindingFlags { get; set; }
    public string ProductId { get; set; } = string.Empty;
    public string DialogTitle { get; set; } = "UniZip Protected Package";
    public string DialogHint { get; set; } = string.Empty;
    public string MasterKeyHashBase64 { get; set; } = string.Empty;
    public string WrappedCekBase64 { get; set; } = string.Empty;
    public string WrapNonceBase64 { get; set; } = string.Empty;
    public string WrapTagBase64 { get; set; } = string.Empty;
    public string PayloadNonceBase64 { get; set; } = string.Empty;
    public string PayloadTagBase64 { get; set; } = string.Empty;
    public string PlainCekBase64 { get; set; } = string.Empty;
    public List<UfeFileMetadata> Files { get; set; } = [];
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class OpenPasswordValidationResult
{
    public bool IsValid { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public byte[] MasterKey { get; set; } = [];
    public bool HasLimit { get; set; }
    public ushort MaxOpenCount { get; set; }
    public DateTime? ExpiryUtc { get; set; }
}
