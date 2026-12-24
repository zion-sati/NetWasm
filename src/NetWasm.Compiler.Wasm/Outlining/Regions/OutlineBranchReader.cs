// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Outlining.Regions;

internal sealed class OutlineBranchReader : IOutlineBranchReader
{
    private const byte Loop = 0x03;
    private const byte Branch = 0x0C;
    private const byte BranchIf = 0x0D;
    private const byte EmptyBlockType = 0x40;

    public bool Read(WasmBody body, WasmOutlineRegion region, TailRegionBounds bounds, int instruction, ISet<int> exits)
    {
        var instructions = body.Instructions;
        var current = instructions[instruction];
        var returns = false;
        var labels = new List<uint>();
        WasmBranchLabels.Read(body.Bytes, current.Offset, labels);
        foreach (var label in labels)
        {
            var target = OutlineOperands.Target(current, label);
            if (target >= bounds.Depth) continue;
            if (current.Opcode is not (Branch or BranchIf))
            {
                throw OutlineFailure.Of(region, $"branches out of itself by 0x{current.Opcode:x2} at instruction {instruction}");
            }
            if (target < 0)
            {
                if (current.Opcode == BranchIf && !body.Results.IsEmpty)
                {
                    throw OutlineFailure.Of(region, $"returns the body's results by br_if at instruction {instruction}");
                }
                returns = true;
                continue;
            }
            var opener = bounds.Around[target];
            if (instructions[opener].Opcode != Loop && OutlineOperands.BlockType(body, opener) != EmptyBlockType)
            {
                throw OutlineFailure.Of(region, $"branches out of itself with values at instruction {instruction}");
            }
            exits.Add(target);
        }
        return returns;
    }
}
