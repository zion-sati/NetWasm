// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Wasm.Units;

// Each string once, and its number after that. A large program's plans name the same methods and types many times over, by
// names hundreds of characters long.
internal sealed class UnitNumberedStringWriter : IUnitStringWriter
{
    // A string the encoding has: this less its number. -1 is no string, and what is not negative a string's length.
    internal const int FirstNumber = -2;

    private readonly Dictionary<string, int> _numbers = new(StringComparer.Ordinal);

    public void Write(UnitModelWriter writer, string value)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);
        if (_numbers.TryGetValue(value, out var number))
        {
            writer.Int(FirstNumber - number);
            return;
        }
        _numbers.Add(value, _numbers.Count);
        writer.Int(value.Length);
        // Names are nearly all ASCII: a byte a character then.
        var isWide = value.AsSpan().ContainsAnyExceptInRange('\0', '\xFF');
        writer.Bool(isWide);
        if (isWide)
            MemoryMarshal.AsBytes(value.AsSpan()).CopyTo(writer.Claim(value.Length * sizeof(char)));
        else
            System.Text.Encoding.Latin1.GetBytes(value, writer.Claim(value.Length));
    }
}
