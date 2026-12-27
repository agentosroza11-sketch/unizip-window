using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using UniZip.Core.Models;

namespace UniZip.Core.Services;

public static class UnlockPasswordService
{
    private const byte TokenVersion = 1;
    private const int HeaderSize = 6; // version(1) + flags(1) + maxOpens(2) + expiryDays(2)
    private const int KeySize = 32;
    private const int TagSize = 8;
    private const int TotalSize = HeaderSize + KeySize + TagSize; // 46 bytes
    private static readonly DateTime EpochUtc = new(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly byte[] MasterSalt = Encoding.UTF8.GetBytes("UniZip-UFE-MasterKey-v1-Agentech");

    public static byte[] DeriveMasterKey(string encryptionKey)
    {
        if (string.IsNullOrEmpty(encryptionKey))
            throw new ArgumentException("Encryption key cannot be empty.", nameof(encryptionKey));

        return Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(encryptionKey),
            MasterSalt,
            50_000,
            HashAlgorithmName.SHA256,
            KeySize);
    }

    public static byte[] ComputeMasterKeyHash(byte[] masterKey) => SHA256.HashData(masterKey);

    public static string GenerateOpenPassword(OpenPasswordOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.EncryptionKey))
            throw new ArgumentException("Encryption key is required.");

        byte[] masterKey = DeriveMasterKey(options.EncryptionKey);
        string normalizedMachineId = HardwareIdService.NormalizeMachineId(options.MachineId);
        byte[] machineSecret = DeriveMachineSecret(normalizedMachineId);

        byte flags = 0;
        ushort maxOpens = 0;
        ushort expiryDays = 0;

        if (options.EnableExpiryOrLimit)
        {
            if (options.MaxOpenCount > 0)
            {
                flags |= 0x01;
                maxOpens = options.MaxOpenCount;
            }
            if (options.ExpiryUtc.HasValue)
            {
                flags |= 0x02;
                int days = (int)Math.Ceiling((options.ExpiryUtc.Value.ToUniversalTime() - EpochUtc).TotalDays);
                expiryDays = (ushort)Math.Clamp(days, 1, ushort.MaxValue);
            }
        }

        byte[] header = new byte[HeaderSize];
        header[0] = TokenVersion;
        header[1] = flags;
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(2, 2), maxOpens);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(4, 2), expiryDays);

        byte[] mask = ComputeMask(machineSecret, header);
        byte[] maskedKey = new byte[KeySize];
        for (int i = 0; i < KeySize; i++)
            maskedKey[i] = (byte)(masterKey[i] ^ mask[i]);

        byte[] tag = ComputeTag(masterKey, header, machineSecret);

        byte[] payload = new byte[TotalSize];
        Buffer.BlockCopy(header, 0, payload, 0, HeaderSize);
        Buffer.BlockCopy(maskedKey, 0, payload, HeaderSize, KeySize);
        Buffer.BlockCopy(tag, 0, payload, HeaderSize + KeySize, TagSize);

        string encoded = ToBase64Url(payload);
        return $"UZK1-{encoded}";
    }

    public static OpenPasswordValidationResult ValidateOpenPassword(
        string openPassword,
        string expectedMachineId,
        byte[] expectedMasterKeyHash,
        DateTime? utcNow = null)
    {
        if (string.IsNullOrWhiteSpace(openPassword))
            return Fail("Open password is required.");

        string trimmed = openPassword.Trim();
        if (!trimmed.StartsWith("UZK1-", StringComparison.OrdinalIgnoreCase))
            return Fail("Invalid open password format.");

        byte[] payload;
        try
        {
            payload = FromBase64Url(trimmed[5..]);
        }
        catch
        {
            return Fail("Corrupted open password encoding.");
        }

        if (payload.Length != TotalSize || payload[0] != TokenVersion)
            return Fail("Unsupported or malformed open password.");

        byte[] header = payload[..HeaderSize];
        byte[] maskedKey = payload[HeaderSize..(HeaderSize + KeySize)];
        byte[] tag = payload[(HeaderSize + KeySize)..TotalSize];

        string normalizedMachineId = HardwareIdService.NormalizeMachineId(expectedMachineId);
        byte[] machineSecret = DeriveMachineSecret(normalizedMachineId);
        byte[] mask = ComputeMask(machineSecret, header);

        byte[] candidateMasterKey = new byte[KeySize];
        for (int i = 0; i < KeySize; i++)
            candidateMasterKey[i] = (byte)(maskedKey[i] ^ mask[i]);

        byte[] expectedTag = ComputeTag(candidateMasterKey, header, machineSecret);
        if (!CryptographicOperations.FixedTimeEquals(tag, expectedTag))
            return Fail("Open password does not match this computer's Machine ID or Encryption Key.");

        byte[] candidateHash = ComputeMasterKeyHash(candidateMasterKey);
        if (!CryptographicOperations.FixedTimeEquals(candidateHash, expectedMasterKeyHash))
            return Fail("Open password does not match this encrypted package.");

        byte flags = header[1];
        ushort maxOpens = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(2, 2));
        ushort expiryDays = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4, 2));

        DateTime? expiryUtc = (flags & 0x02) != 0 ? EpochUtc.AddDays(expiryDays) : null;
        DateTime now = (utcNow ?? DateTime.UtcNow).ToUniversalTime();
        if (expiryUtc.HasValue && now > expiryUtc.Value)
            return Fail($"This open password expired on {expiryUtc.Value:yyyy-MM-dd}.");

        return new OpenPasswordValidationResult
        {
            IsValid = true,
            MasterKey = candidateMasterKey,
            HasLimit = (flags & 0x03) != 0,
            MaxOpenCount = (flags & 0x01) != 0 ? maxOpens : (ushort)0,
            ExpiryUtc = expiryUtc
        };
    }

    private static byte[] DeriveMachineSecret(string normalizedMachineId) =>
        SHA256.HashData(Encoding.UTF8.GetBytes($"UNIZIP-MACHINE-SECRET-V1:{normalizedMachineId}"));

    private static byte[] ComputeMask(byte[] machineSecret, byte[] header)
    {
        byte[] input = new byte[machineSecret.Length + header.Length + 12];
        Buffer.BlockCopy(Encoding.ASCII.GetBytes("UNIZIP-MASK!"), 0, input, 0, 12);
        Buffer.BlockCopy(machineSecret, 0, input, 12, machineSecret.Length);
        Buffer.BlockCopy(header, 0, input, 12 + machineSecret.Length, header.Length);
        return SHA256.HashData(input);
    }

    private static byte[] ComputeTag(byte[] masterKey, byte[] header, byte[] machineSecret)
    {
        byte[] data = new byte[header.Length + machineSecret.Length];
        Buffer.BlockCopy(header, 0, data, 0, header.Length);
        Buffer.BlockCopy(machineSecret, 0, data, header.Length, machineSecret.Length);
        byte[] full = HMACSHA256.HashData(masterKey, data);
        return full[..TagSize];
    }

    private static OpenPasswordValidationResult Fail(string message) =>
        new() { IsValid = false, ErrorMessage = message };

    private static string ToBase64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    private static byte[] FromBase64Url(string text)
    {
        string padded = text.Replace('-', '+').Replace('_', '/');
        int mod = padded.Length % 4;
        if (mod == 2) padded += "==";
        else if (mod == 3) padded += "=";
        return Convert.FromBase64String(padded);
    }
}
