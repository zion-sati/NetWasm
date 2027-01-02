// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// The compile a kept file is of, as its last bytes: each compile has an ID of its own, so files of two compiles, or one cut short,
/// are never read as one compile.
/// </summary>
internal static class UnitCompileStamp
{
    public const int Size = 16;

    public static void Write(Stream destination, Guid compile)
    {
        ArgumentNullException.ThrowIfNull(destination);
        Span<byte> bytes = stackalloc byte[Size];
        compile.TryWriteBytes(bytes);
        destination.Write(bytes);
    }

    public static Guid Read(BinaryReader source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Span<byte> bytes = stackalloc byte[Size];
        source.BaseStream.ReadExactly(bytes);
        return new(bytes);
    }
}
