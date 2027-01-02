// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO.Hashing;

namespace NetWasm.Compiler.Metadata.Inputs;

internal static class ContentFingerprint
{
    public static InputFingerprint Of(ReadOnlySpan<byte> bytes)
    {
        var digest = XxHash128.HashToUInt128(bytes);
        return new((ulong)(digest >> 64), (ulong)digest);
    }
}
