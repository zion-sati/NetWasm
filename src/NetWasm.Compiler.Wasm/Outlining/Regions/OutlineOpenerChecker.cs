// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Outlining.Regions;

internal sealed class OutlineOpenerChecker : IOutlineOpenerChecker
{
    private const byte TryTable = 0x1F;
    private const byte EmptyBlockType = 0x40;

    public void Check(WasmBody body, WasmOutlineRegion region, TailRegionBounds bounds, int instruction)
    {
        CheckType(body, region, instruction);
        var opener = body.Instructions[instruction];
        if (opener.Opcode != TryTable) return;
        foreach (var label in CatchLabels(body, instruction))
        {
            if (OutlineOperands.Target(opener, label) < bounds.Depth)
            {
                throw OutlineFailure.Of(region, $"catches at instruction {instruction} into a construct outside it");
            }
        }
    }

    private static void CheckType(WasmBody body, WasmOutlineRegion region, int instruction)
    {
        var type = OutlineOperands.BlockType(body, instruction);
        if (type is not (EmptyBlockType or (byte)WasmValueType.I32 or (byte)WasmValueType.I64 or (byte)WasmValueType.F32 or
            (byte)WasmValueType.F64 or (byte)WasmValueType.V128))
        {
            throw OutlineFailure.Of(region, $"opens a construct with block type 0x{type:x2} at instruction {instruction}");
        }
    }

    // A try_table's catch labels: each clause is a kind, a tag for catch and catch_ref, and a label.
    private static List<uint> CatchLabels(WasmBody body, int instruction)
    {
        var bytes = body.Bytes;
        var position = body.Instructions[instruction].Offset + 2;
        var labels = new List<uint>();
        var clauses = Unsigned(bytes, ref position);
        for (var clause = 0u; clause < clauses; clause++)
        {
            if (bytes[position++] is 0x00 or 0x01) Unsigned(bytes, ref position);
            labels.Add(Unsigned(bytes, ref position));
        }
        return labels;
    }

    private static uint Unsigned(byte[] bytes, ref int position)
    {
        uint value = 0;
        var shift = 0;
        byte current;
        do
        {
            current = bytes[position++];
            value |= (uint)(current & 0x7F) << shift;
            shift += 7;
        }
        while ((current & 0x80) != 0);
        return value;
    }
}
