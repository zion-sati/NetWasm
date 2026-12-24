// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Reads the WebAssembly binary format's primitives from a function body, one after the other.</summary>
internal ref struct WasmBodyReader(ReadOnlySpan<byte> bytes)
{
    private readonly ReadOnlySpan<byte> _bytes = bytes;

    public int Position { get; private set; }

    // A reader at the body's first instruction, past its local declarations.
    public static WasmBodyReader AtCode(ReadOnlySpan<byte> body)
    {
        var reader = new WasmBodyReader(body);
        var groups = reader.Unsigned();
        for (var group = 0u; group < groups; group++)
        {
            reader.Unsigned();
            reader.ValueType();
        }
        return reader;
    }

    public static InvalidDataException Unsupported(string what, int offset) =>
        new($"The function body has {what} at byte {offset}, which unit relocation cannot decode.");

    public void Seek(int position) => Position = position;

    public byte Byte()
    {
        if (Position >= _bytes.Length) throw Truncated();
        return _bytes[Position++];
    }

    public void Skip(int count)
    {
        if (Position + count > _bytes.Length) throw Truncated();
        Position += count;
    }

    public uint Unsigned()
    {
        var value = Unsigned64();
        if (value > uint.MaxValue) throw new InvalidDataException("A u32 LEB128 overflows.");
        return (uint)value;
    }

    public ulong Unsigned64()
    {
        ulong value = 0;
        for (var shift = 0; shift < 70; shift += 7)
        {
            var next = Byte();
            value |= (ulong)(next & 0x7F) << shift;
            if ((next & 0x80) == 0) return value;
        }
        throw new InvalidDataException("A LEB128 is longer than ten bytes.");
    }

    public long Signed()
    {
        long value = 0;
        var shift = 0;
        byte next;
        do
        {
            if (shift >= 70) throw new InvalidDataException("A LEB128 is longer than ten bytes.");
            next = Byte();
            value |= (long)(next & 0x7F) << shift;
            shift += 7;
        }
        while ((next & 0x80) != 0);
        if (shift < 64 && (next & 0x40) != 0) value |= -1L << shift;
        return value;
    }

    public WasmIndexOperand Index(WasmIndexSpace space)
    {
        var start = Position;
        var value = Unsigned();
        return new(start, Position - start, space, value);
    }

    public void ValueType()
    {
        var start = Position;
        var type = Byte();
        if (type is 0x63 or 0x64) throw Unsupported("a GC reference value type", start);
    }

    private readonly InvalidDataException Truncated() =>
        new($"The function body ends inside an instruction at byte {Position}.");
}
