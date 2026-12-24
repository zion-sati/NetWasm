// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// A method's control flow, as the loop analyses read it: each block's first instruction index, and which instruction
// in a block pushed each value another one consumes.
internal sealed record LoopMethod(
    CilMethodBody Body, ControlFlowGraph Graph, DominatorTree Dominators, int[] BlockStarts, StackSlotProducers Producers)
{
    // The indices of a block's instructions.
    public IEnumerable<int> Indices(int block) =>
        Enumerable.Range(BlockStarts[block], Graph.Blocks[block].Instructions.Length);
}
