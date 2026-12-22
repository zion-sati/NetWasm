// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ILoopMethodBuilder
{
    // The loop analyses' view of a method whose graph is validated: each block's first instruction index, and the
    // producer table read from the given instruction entry stacks.
    LoopMethod Build(ControlFlowGraph graph, DominatorTree dominators, StackDictionary instructionEntryStacks);
}

// A block's first instruction is found in the graph's body; its index is where the block starts.
internal sealed class LoopMethodBuilder : ILoopMethodBuilder
{
    public LoopMethod Build(ControlFlowGraph graph, DominatorTree dominators, StackDictionary instructionEntryStacks)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(dominators);
        ArgumentNullException.ThrowIfNull(instructionEntryStacks);
        var body = graph.MethodBody;
        var starts = new int[graph.Blocks.Length];
        for (var index = 0; index < graph.Blocks.Length; index++)
        {
            starts[index] = CilInstructionIndex.Of(body.Instructions, graph.Blocks[index].Instructions[0]);
        }
        return new LoopMethod(body, graph, dominators, starts, new StackSlotProducers(body, instructionEntryStacks));
    }
}
