// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

internal sealed class LoopStoreCounter : ILoopStoreCounter
{
    public IReadOnlyDictionary<int, int> Count(ControlFlowGraph graph, ArrayLoopInduction loop) =>
        loop.LoopBlocks.SelectMany(block => graph.GetBlock(block).Instructions)
            .Where(instruction => instruction.Operation == CilOperation.StoreLocal)
            .GroupBy(instruction => ((CilOperand.Index)instruction.Operand).Value)
            .ToDictionary(group => group.Key, group => group.Count());
}
