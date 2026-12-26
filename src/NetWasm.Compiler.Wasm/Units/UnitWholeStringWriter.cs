// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Wasm.Units;

// Each string in full, so an encoding compares and copies on its own.
internal sealed class UnitWholeStringWriter : IUnitStringWriter
{
    internal static UnitWholeStringWriter Instance { get; } = new();

    public void Write(UnitModelWriter writer, string value)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);
        writer.Int(value.Length);
        MemoryMarshal.AsBytes(value.AsSpan()).CopyTo(writer.Claim(value.Length * sizeof(char)));
    }
}
