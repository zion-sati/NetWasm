// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ComponentModel.Merging;

/// <summary>Writes an input's element and data segments with their indices where they landed.</summary>
internal static class WasmMergeSegmentWriter
{
    // An element segment, with its table, offset and functions where they landed. An active
    // segment for table 0, which moved, names its table, as the form with a table index does.
    public static void Element(WasmMergeModule module, WasmMergeIndices indices, int start, WasmMergeSink section)
    {
        ReadOnlySpan<byte> bytes = module.Bytes;
        var at = start;
        var flags = WasmMergeRead.Unsigned(bytes, ref at);
        var written = flags;
        var table = 0;
        if ((flags & 1) == 0)
        {
            table = WasmExpressionRemapper.Mapped(indices.Tables!, (flags & 2) != 0 ? WasmMergeRead.Unsigned(bytes, ref at) : 0);
            if (table != 0) written |= 2;
        }
        section.Unsigned(written);
        if ((flags & 1) == 0)
        {
            if ((written & 2) != 0) section.Unsigned((uint)table);
            at = WasmExpressionRemapper.Constant(bytes, at, indices, section);
        }
        if ((flags & 3) != 0)
        {
            section.Byte(WasmMergeRead.Byte(bytes, ref at));
        }
        else if ((written & 3) != 0)
        {
            // The table-index form names its element kind: functions, or references to them.
            section.Byte((flags & 4) != 0 ? (byte)0x70 : (byte)0x00);
        }
        var count = WasmMergeRead.Unsigned(bytes, ref at);
        section.Unsigned(count);
        for (; count > 0; count--)
        {
            if ((flags & 4) != 0)
                at = WasmExpressionRemapper.Constant(bytes, at, indices, section);
            else
                section.Unsigned((uint)WasmExpressionRemapper.Mapped(indices.Functions!, WasmMergeRead.Unsigned(bytes, ref at)));
        }
    }

    // A data segment, with its memory and offset where they landed. An active segment for memory
    // 0, which moved, names its memory.
    public static void Data(WasmMergeModule module, WasmMergeIndices indices, int start, WasmMergeSink section)
    {
        ReadOnlySpan<byte> bytes = module.Bytes;
        var at = start;
        var flags = WasmMergeRead.Unsigned(bytes, ref at);
        if (flags == 1)
        {
            section.Unsigned(1);
        }
        else
        {
            var memory = WasmExpressionRemapper.Mapped(indices.Memories!, flags == 2 ? WasmMergeRead.Unsigned(bytes, ref at) : 0);
            if (flags == 2 || memory != 0)
            {
                section.Unsigned(2);
                section.Unsigned((uint)memory);
            }
            else
            {
                section.Unsigned(0);
            }
            at = WasmExpressionRemapper.Constant(bytes, at, indices, section);
        }
        var length = WasmMergeRead.Unsigned(bytes, ref at);
        section.Unsigned(length);
        section.Write(WasmMergeRead.Bytes(bytes, ref at, length));
    }
}
