using System.Security.Cryptography;

namespace UniZip.Core.Services;

public sealed class FileHashResult
{
    public string FilePath { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public string Crc32 { get; set; } = string.Empty;
    public string Crc64 { get; set; } = string.Empty;
    public string Md5 { get; set; } = string.Empty;
    public string Sha1 { get; set; } = string.Empty;
    public string Sha256 { get; set; } = string.Empty;
    public string Sha512 { get; set; } = string.Empty;
}

public static class HashService
{
    private static readonly uint[] Crc32Table = BuildCrc32Table();
    private static readonly ulong[] Crc64Table = BuildCrc64Table();

    private static uint[] BuildCrc32Table()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[i] = c;
        }
        return table;
    }

    private static ulong[] BuildCrc64Table()
    {
        // CRC-64-XZ (ECMA-182 reversed polynomial, same as 7-Zip / NanaZip)
        const ulong poly = 0xC96C5795D7870F42UL;
        var table = new ulong[256];
        for (ulong i = 0; i < 256; i++)
        {
            ulong c = i;
            for (int k = 0; k < 8; k++)
                c = (c & 1) != 0 ? poly ^ (c >> 1) : c >> 1;
            table[i] = c;
        }
        return table;
    }

    public static async Task<FileHashResult> ComputeAllHashesAsync(
        string filePath,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            var fi = new FileInfo(filePath);
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 128);

            uint crc32 = 0xFFFFFFFFu;
            ulong crc64 = 0xFFFFFFFFFFFFFFFFUL;
            using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
            using var sha1 = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
            using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using var sha512 = IncrementalHash.CreateHash(HashAlgorithmName.SHA512);

            byte[] buffer = new byte[1024 * 128];
            long totalRead = 0;
            int read;
            while ((read = fs.Read(buffer, 0, buffer.Length)) > 0)
            {
                ct.ThrowIfCancellationRequested();
                for (int i = 0; i < read; i++)
                {
                    byte b = buffer[i];
                    crc32 = Crc32Table[(crc32 ^ b) & 0xFF] ^ (crc32 >> 8);
                    crc64 = Crc64Table[(crc64 ^ b) & 0xFF] ^ (crc64 >> 8);
                }
                md5.AppendData(buffer, 0, read);
                sha1.AppendData(buffer, 0, read);
                sha256.AppendData(buffer, 0, read);
                sha512.AppendData(buffer, 0, read);

                totalRead += read;
                if (fi.Length > 0)
                    progress?.Report((double)totalRead / fi.Length * 100.0);
            }

            crc32 ^= 0xFFFFFFFFu;
            crc64 ^= 0xFFFFFFFFFFFFFFFFUL;

            return new FileHashResult
            {
                FilePath = filePath,
                FileSize = fi.Length,
                Crc32 = crc32.ToString("X8"),
                Crc64 = crc64.ToString("X16"),
                Md5 = Convert.ToHexString(md5.GetHashAndReset()),
                Sha1 = Convert.ToHexString(sha1.GetHashAndReset()),
                Sha256 = Convert.ToHexString(sha256.GetHashAndReset()),
                Sha512 = Convert.ToHexString(sha512.GetHashAndReset())
            };
        }, ct);
    }
}
