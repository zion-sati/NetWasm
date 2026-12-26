// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Collections.Immutable;
using System.IO;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>One order as a segment holds it: the count of its numbers, then each by its distance from the one before it, in LEB128.</summary>
internal static class UnitOrderCodec
{
    // A number's kind, value and offset, the most they take.
    private const int MaximumNumberLength = 1 + 2 * UnitLeb128.MaximumLength;

    internal static long MaximumLength(int count) => UnitLeb128.MaximumLength + (long)count * MaximumNumberLength;

    internal static void Write(IBufferWriter<byte> bytes, ImmutableArray<ProgramNumber> order)
    {
        UnitCodeNumbersCodec.Unsigned(bytes, (uint)order.Length);
        var before = 0;
        foreach (var number in order)
        {
            UnitCodeNumbersCodec.Byte(bytes, (byte)number.Kind);
            UnitCodeNumbersCodec.Signed(bytes, (long)number.Value - before);
            UnitCodeNumbersCodec.Signed(bytes, number.Offset);
            before = number.Value;
        }
    }

    internal static ImmutableArray<ProgramNumber> Read(ReadOnlySpan<byte> bytes)
    {
        var reader = new WasmBodyReader(bytes);
        var order = ImmutableArray.CreateBuilder<ProgramNumber>();
        var before = 0;
        for (var numbers = reader.Unsigned(); numbers != 0; numbers--)
        {
            var kind = (ProgramNumberKind)reader.Byte();
            before = UnitCodeNumbersCodec.Integer(before + reader.Signed());
            order.Add(new ProgramNumber(kind, before).Plus(UnitCodeNumbersCodec.Integer(reader.Signed())));
        }
        return reader.Position == bytes.Length
            ? order.ToImmutable()
            : throw new InvalidDataException("An order of a unit's numbers is longer than it reads.");
    }
}
