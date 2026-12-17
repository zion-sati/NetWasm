// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

// A value type as the module encodes it: one byte for a number, vector or abstract reference type, or a typed
// reference's byte (ref or ref null) and its heap type, a signed LEB128 that is a type index or, below zero, an
// abstract heap type. A build that merges similar functions passes typed references to the functions a merged body
// calls.
internal readonly record struct WasmValueType(byte Code, int HeapType = 0)
{
    private const byte NullableReference = 0x63;
    private const byte Reference = 0x64;
    private const int MaxHeapTypeBits = 33;

    public static WasmValueType Read(ReadOnlySpan<byte> bytes, ref int at)
    {
        var code = WasmMergeRead.Byte(bytes, ref at);
        return code is NullableReference or Reference ? new(code, HeapTypeAt(bytes, ref at)) : new(code);
    }

    public void Write(WasmMergeSink sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        sink.Byte(Code);
        if (Code is not (NullableReference or Reference)) return;
        long value = HeapType;
        while (true)
        {
            var next = (byte)(value & 0x7f);
            value >>= 7;
            if (value == 0 && (next & 0x40) == 0 || value == -1 && (next & 0x40) != 0)
            {
                sink.Byte(next);
                return;
            }
            sink.Byte((byte)(next | 0x80));
        }
    }

    private static int HeapTypeAt(ReadOnlySpan<byte> bytes, ref int at)
    {
        long value = 0;
        var shift = 0;
        byte next;
        do
        {
            if (shift >= MaxHeapTypeBits) throw WasmMergeRead.Invalid("a core module holds a heap type over 33 bits");
            next = WasmMergeRead.Byte(bytes, ref at);
            value |= (long)(next & 0x7f) << shift;
            shift += 7;
        }
        while ((next & 0x80) != 0);
        if ((next & 0x40) != 0) value |= -1L << shift;
        return value is >= int.MinValue and <= int.MaxValue
            ? (int)value
            : throw WasmMergeRead.Invalid("a core module holds a heap type out of range");
    }
}
