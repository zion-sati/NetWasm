// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.IO.Hashing;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis;

internal sealed class ProgramItemHasher : IProgramItemHasher
{
    public InputFingerprint Hash(int kind, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var hash = new XxHash128();
        Span<byte> prefix = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(prefix, kind);
        hash.Append(prefix);
        hash.Append(MemoryMarshal.AsBytes(name.AsSpan()));
        var digest = hash.GetCurrentHashAsUInt128();
        return new((ulong)(digest >> 64), (ulong)digest);
    }
}
