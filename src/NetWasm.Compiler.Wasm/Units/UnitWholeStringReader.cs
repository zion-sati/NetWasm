// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Wasm.Units;

internal sealed class UnitWholeStringReader : IUnitStringReader
{
    internal static UnitWholeStringReader Instance { get; } = new();

    public string? Read(UnitModelReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var length = reader.Int();
        return length < 0 ? null : new string(MemoryMarshal.Cast<byte, char>(reader.Take(checked(length * sizeof(char)))));
    }
}
