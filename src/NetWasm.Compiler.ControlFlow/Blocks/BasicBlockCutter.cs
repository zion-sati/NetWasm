// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Blocks;

internal sealed class BasicBlockCutter : IBasicBlockCutter
{
    public CutBlocks Cut(ImmutableArray<CilInstruction> instructions, bool[] leaders)
    {
        // Instructions are in offset order, so each leader starts the next block.
        var blockCount = 0;
        foreach (var instruction in instructions)
        {
            if (leaders[instruction.Offset]) blockCount++;
        }
        var blocks = ImmutableArray.CreateBuilder<BasicBlock>(blockCount);
        var blockAtOffset = new int[leaders.Length];
        Array.Fill(blockAtOffset, -1);
        var start = 0;
        for (var index = 1; index <= instructions.Length; index++)
        {
            if (index < instructions.Length && !leaders[instructions[index].Offset])
                continue;
            var block = new BasicBlock(blocks.Count, instructions[start].Offset,
                ImmutableArray.Create(instructions, start, index - start));
            blockAtOffset[block.StartOffset] = block.Index;
            blocks.Add(block);
            start = index;
        }

        return new(blocks.MoveToImmutable(), blockAtOffset);
    }
}
