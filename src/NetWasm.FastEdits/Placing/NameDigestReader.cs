// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.FastEdits.Placing;

/// <summary>
/// Takes the digests from nwc, which made them of what it wrote. To read a large program's names again takes longer than all else
/// that places an edit.
/// </summary>
internal sealed class NameDigestReader : INameDigestReader
{
    public (string? Types, string? Methods) Read(string module, string? types, string? methods)
    {
        ArgumentException.ThrowIfNullOrEmpty(module);
        var noted = ReadNote(module + NameDigests.Suffix);
        return (Digest(types, noted, noted?.Types), Digest(methods, noted, noted?.Methods));
    }

    private static NameDigests? ReadNote(string path)
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllBytes(path), LoadedCompilerJsonContext.Default.NameDigests);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    // Null for names that nwc did not write, because the edit did not change them. Without a digest of nwc those that are there get one here.
    private static string? Digest(string? path, NameDigests? note, NameDigest? noted)
    {
        if (path is null || note is not null && noted is null && !File.Exists(path)) return null;
        if (noted is { Sha256.Length: 2 * SHA256.HashSizeInBytes })
            return new FileInfo(path).Length == noted.Length ? noted.Sha256 : throw new BuildNeededException($"nwc wrote another {Path.GetFileName(path)} than it says");
        using var content = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(content));
    }
}
