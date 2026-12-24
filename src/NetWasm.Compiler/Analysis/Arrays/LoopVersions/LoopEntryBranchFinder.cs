// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

internal sealed class LoopEntryBranchFinder : ILoopEntryBranchFinder
{
    public ImmutableArray<int>? Find(ControlFlowGraph graph, ArrayLoopInduction loop)
    {
        var entries = graph.Predecessors[loop.GuardBlock].Where(block => !loop.LoopBlocks.Contains(block))
            .Select(block => graph.GetBlock(block).Instructions[^1]).ToArray();
        return entries.Any(instruction => instruction.Operation != CilOperation.Branch)
            ? null
            : [.. entries.Select(instruction => instruction.Offset)];
    }
}
