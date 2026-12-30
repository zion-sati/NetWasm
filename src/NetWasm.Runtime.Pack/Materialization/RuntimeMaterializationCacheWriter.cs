// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace NetWasm.Runtime.Pack.Materialization;

internal sealed class RuntimeMaterializationCacheWriter(
    Action<string, string>? replace = null,
    Action<TimeSpan>? pause = null) : IRuntimeMaterializationCacheWriter
{
    // Windows refuses to replace a file while another build reads or replaces it, which takes a moment. The pauses grow
    // by this much and are a quarter of a second in all.
    public const int Attempts = 10;
    private static readonly TimeSpan PauseStep = TimeSpan.FromMilliseconds(5);

    private readonly Action<string, string> _replace = replace ?? ((from, to) => File.Move(from, to, overwrite: true));
    private readonly Action<TimeSpan> _pause = pause ?? Thread.Sleep;

    private static readonly byte[] Magic = "NWRCACHE"u8.ToArray();
    private const int SchemaVersion = 3;

    public void Write(
        string cacheDirectory,
        RuntimeMaterializationCacheSlot slot,
        RuntimeMaterializationCacheKey key,
        byte[] bytes,
        string sha256,
        RuntimeNativeCacheEvidence? nativeEvidence = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(bytes);
        if (sha256.Length != 64 || !sha256.All(Uri.IsHexDigit) ||
            !string.Equals(CalculateDigest(bytes), sha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The NetWasm runtime cache artifact digest is invalid.");
        }

        var evidenceBytes = JsonSerializer.SerializeToUtf8Bytes(nativeEvidence, RuntimePackJsonContext.Default.RuntimeNativeCacheEvidence);
        var evidenceDigest = CalculateDigest(evidenceBytes);
        var path = RuntimeMaterializationCachePaths.Entry(cacheDirectory, slot);
        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        var temporaryPath = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None))
            {
                using var digest = SHA256.Create();
                using (var hashing = new CryptoStream(stream, digest, CryptoStreamMode.Write, leaveOpen: true))
                using (var writer = new BinaryWriter(hashing, Encoding.UTF8, leaveOpen: true))
                {
                    writer.Write(Magic);
                    writer.Write(SchemaVersion);
                    writer.Write(key.Value);
                    writer.Write(bytes.LongLength);
                    writer.Write(sha256.ToLowerInvariant());
                    writer.Write(evidenceBytes.Length);
                    writer.Write(evidenceDigest);
                    writer.Write(evidenceBytes);
                    writer.Write(bytes);
                    writer.Flush();
                    hashing.FlushFinalBlock();
                }
                // Bind the version, key, lengths, evidence and module as one entry.
                // This is corruption detection, not an authentication mechanism.
                stream.Write(digest.Hash!);
                stream.Flush(flushToDisk: true);
            }

            Replace(temporaryPath, path);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private void Replace(string temporaryPath, string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                _replace(temporaryPath, path);
                return;
            }
            catch (Exception exception) when (
                attempt < Attempts && exception is (IOException or UnauthorizedAccessException))
            {
                _pause(PauseStep * attempt);
            }
        }
    }

    private static string CalculateDigest(byte[] bytes) =>
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
