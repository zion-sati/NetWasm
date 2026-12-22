// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks.Receivers;

internal sealed class DominatingStoreProver(IControlFlowDominanceAnalyzer dominance) : IDominatingStoreProver
{
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));

    public IEnumerable<int> Prove(ControlFlowGraph graph, IReadOnlyList<UnprovenReceiver> unproven,
        IReadOnlyDictionary<Slot, int> constructedStores)
    {
        if (unproven.Count == 0 || constructedStores.Count == 0) return [];
        // A value loaded before its block stored the slot is the one that block
        // entered with: proven when the slot's one store is in another block that
        // dominates the one that loaded it.
        var dominators = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        return unproven
            .Where(access => constructedStores.TryGetValue(access.Slot, out var storeBlock) && storeBlock != access.LoadedIn &&
                dominators[access.LoadedIn].Contains(storeBlock))
            .Select(static access => access.Offset)
            .ToArray();
    }
}
