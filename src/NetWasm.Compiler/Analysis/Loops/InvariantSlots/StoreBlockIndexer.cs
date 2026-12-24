// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

internal sealed class StoreBlockIndexer(IControlFlowDominanceAnalyzer dominance) : IStoreBlockIndexer
{
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));

    public StoreBlockIndex Index(ControlFlowGraph graph, IReadOnlyDictionary<Slot, List<int>> stores, int[] blockOf)
    {
        var walk = DominatorTreeWalk.Of(graph, _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks));
        return new(walk, stores.ToDictionary(
            static entry => entry.Key,
            entry => entry.Value
                .Select(index => blockOf[index])
                .Where(walk.Covers)
                .Select(walk.Position)
                .Distinct()
                .Order()
                .ToArray()));
    }
}
