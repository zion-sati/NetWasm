// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>One bit for each query of a segment.</summary>
internal static class UnitQueryBits
{
    public static int Length(int queries) => UnitStoreFormat.Align8((queries + 7) / 8);

    public static byte[] All(int queries)
    {
        var bits = new byte[Length(queries)];
        for (var id = 0; id < queries; id++) Set(bits, id);
        return bits;
    }

    public static void Set(Span<byte> bits, int id) => bits[id >> 3] |= (byte)(1 << (id & 7));

    public static bool Contains(ReadOnlySpan<byte> bits, int id) => (bits[id >> 3] & (1 << (id & 7))) != 0;
}
