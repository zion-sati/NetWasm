// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Wasm.Units;

internal sealed class UnitNumberedStringReader : IUnitStringReader
{
    private readonly List<string> _strings = [];

    public string? Read(UnitModelReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var tag = reader.Int();
        if (tag == -1) return null;
        if (tag <= UnitNumberedStringWriter.FirstNumber)
        {
            var number = UnitNumberedStringWriter.FirstNumber - tag;
            return number < _strings.Count ? _strings[number] : throw new InvalidDataException("A unit value refers to an unknown string.");
        }
        var value = reader.Bool()
            ? new string(MemoryMarshal.Cast<byte, char>(reader.Take(checked(tag * sizeof(char)))))
            : System.Text.Encoding.Latin1.GetString(reader.Take(tag));
        _strings.Add(value);
        return value;
    }
}
