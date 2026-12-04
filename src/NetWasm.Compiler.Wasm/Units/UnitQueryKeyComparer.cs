// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO.Hashing;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// Compares recorded queries by kind and key text, hashing the key with XXH3 rather than string's randomized hash: a
/// method records the canonical name of every type its type tests match, and on the issue-253 three-app at O0 recording
/// was about two fifths of type test emission, hashing those names about a sixth.
/// </summary>
internal sealed class UnitQueryKeyComparer : IEqualityComparer<(UnitQueryKind Kind, string Key)>
{
    public static UnitQueryKeyComparer Instance { get; } = new();

    public bool Equals((UnitQueryKind Kind, string Key) x, (UnitQueryKind Kind, string Key) y) =>
        x.Kind == y.Kind && string.Equals(x.Key, y.Key, StringComparison.Ordinal);

    public int GetHashCode((UnitQueryKind Kind, string Key) obj) =>
        (int)XxHash3.HashToUInt64(MemoryMarshal.AsBytes(obj.Key.AsSpan()), (long)obj.Kind);
}
