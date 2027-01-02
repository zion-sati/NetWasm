// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace NetWasm.FastEdits.Environments;

/// <summary>Tells whether another process has the same variables. Their values may be secret, and this is in a file.</summary>
/// <param name="Salt">Another one in each note, so that nobody has a list of digests to compare with.</param>
/// <param name="Digest">Of all names and values together.</param>
internal sealed record EnvironmentNote(ImmutableArray<string> Names, string Salt, string Digest)
{
    // No variable has a zero character in it.
    public static string DigestOf(string salt, IEnumerable<string> namesAndValues) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Convert.FromHexString(salt), MemoryMarshal.AsBytes(string.Join('\0', namesAndValues).AsSpan())));
}
