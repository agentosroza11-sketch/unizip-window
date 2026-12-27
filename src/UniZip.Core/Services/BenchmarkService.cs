using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;

namespace UniZip.Core.Services;

public sealed class BenchmarkResult
{
    public int ThreadCount { get; set; }
    public double CompressSpeedMBs { get; set; }
    public double DecompressSpeedMBs { get; set; }
    public double AesGcmSpeedMBs { get; set; }
    public int RatingMips { get; set; }
}

public static class BenchmarkService
{
    public static async Task<BenchmarkResult> RunBenchmarkAsync(CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            int threads = Environment.ProcessorCount;
            const int blockSize = 4 * 1024 * 1024; // 4 MB per thread
            byte[] sample = new byte[blockSize];
            for (int i = 0; i < sample.Length; i++)
                sample[i] = (byte)((i * 31 + (i >> 8)) & 0x7F);

            // 1. Compression benchmark
            byte[][] compressed = new byte[threads][];
            var sw = Stopwatch.StartNew();
            Parallel.For(0, threads, new ParallelOptions { CancellationToken = ct }, idx =>
            {
                using var ms = new MemoryStream();
                using (var def = new BrotliStream(ms, CompressionLevel.Fastest, leaveOpen: true))
                    def.Write(sample);
                compressed[idx] = ms.ToArray();
            });
            sw.Stop();
            double totalMb = (double)(blockSize * (long)threads) / (1024.0 * 1024.0);
            double compSpeed = totalMb / Math.Max(0.001, sw.Elapsed.TotalSeconds);

            // 2. Decompression benchmark
            sw.Restart();
            Parallel.For(0, threads, new ParallelOptions { CancellationToken = ct }, idx =>
            {
                using var src = new MemoryStream(compressed[idx]);
                using var brotli = new BrotliStream(src, CompressionMode.Decompress);
                byte[] outBuf = new byte[blockSize];
                int offset = 0;
                while (offset < outBuf.Length)
                {
                    int r = brotli.Read(outBuf, offset, outBuf.Length - offset);
                    if (r <= 0) break;
                    offset += r;
                }
            });
            sw.Stop();
            double decompSpeed = totalMb / Math.Max(0.001, sw.Elapsed.TotalSeconds);

            // 3. AES-256-GCM encryption throughput benchmark (for .uzp & UFE EXE)
            byte[] key = RandomNumberGenerator.GetBytes(32);
            byte[] nonce = RandomNumberGenerator.GetBytes(12);
            sw.Restart();
            Parallel.For(0, threads, new ParallelOptions { CancellationToken = ct }, _ =>
            {
                byte[] cipher = new byte[blockSize];
                byte[] tag = new byte[16];
                using var aes = new AesGcm(key, 16);
                aes.Encrypt(nonce, sample, cipher, tag);
            });
            sw.Stop();
            double aesSpeed = totalMb / Math.Max(0.001, sw.Elapsed.TotalSeconds);

            int mips = (int)Math.Round((compSpeed * 18.0) + (decompSpeed * 4.5));
            return new BenchmarkResult
            {
                ThreadCount = threads,
                CompressSpeedMBs = Math.Round(compSpeed, 1),
                DecompressSpeedMBs = Math.Round(decompSpeed, 1),
                AesGcmSpeedMBs = Math.Round(aesSpeed, 1),
                RatingMips = mips
            };
        }, ct);
    }
}
