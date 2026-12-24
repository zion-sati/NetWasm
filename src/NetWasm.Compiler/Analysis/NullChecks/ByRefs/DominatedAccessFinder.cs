// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

// A slot loaded before the block stored it holds what it held when the block began: non-null when every
// store of it is non-null and a block that strictly dominates this one dereferenced it or stored it.
internal sealed class DominatedAccessFinder(IControlFlowDominanceAnalyzer dominance) : IDominatedAccessFinder
{
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ??
        throw new ArgumentNullException(nameof(dominance));

    public IEnumerable<int> Find(ControlFlowGraph graph, ByRefMethodFacts facts, ByRefEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(evidence);
        var found = new List<int>();
        if (evidence.Unproven.Count == 0 || evidence.ShownNonNull.Count == 0) return found;
        var walk = DominatorTreeWalk.Of(graph, _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks));
        var below = new Dictionary<Slot, StrictlyDominatedBlocks?>();
        foreach (var (block, offset, slots) in evidence.Unproven)
        {
            if (slots.All(slot => Below(slot, walk, below, facts, evidence)?.Contains(block) == true)) found.Add(offset);
        }
        return found;
    }

    // The blocks a slot holds a non-null address on entry to, found once per slot: none unless every store of it is of a
    // non-null one.
    private static StrictlyDominatedBlocks? Below(Slot slot, DominatorTreeWalk walk, Dictionary<Slot, StrictlyDominatedBlocks?> below,
        ByRefMethodFacts facts, ByRefEvidence evidence)
    {
        if (below.TryGetValue(slot, out var known)) return known;
        return below[slot] = evidence.ShownNonNull.TryGetValue(slot, out var blocks) &&
            evidence.NonNullStores.GetValueOrDefault(slot) == facts.Stores.GetValueOrDefault(slot)
                ? StrictlyDominatedBlocks.Of(walk, blocks)
                : null;
    }
}
