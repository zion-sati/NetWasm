// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Security.Cryptography;

namespace NetWasm.Compiler.ComponentModel.HotReload;

/// <summary>
/// Which build of which program a module is. A patch is one too, <see cref="From"/> the build it applies to: a running
/// program at any other needs a new start.
/// </summary>
public sealed record HotReloadBuild(string Program, string Id, string? From = null)
{
    /// <summary>A build's ID: the first 16 bytes of its module's SHA-256, as 32 lowercase hexadecimal digits.</summary>
    public static string Identify(ReadOnlySpan<byte> module)
    {
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(module, hash);
        return Convert.ToHexStringLower(hash[..16]);
    }
}
