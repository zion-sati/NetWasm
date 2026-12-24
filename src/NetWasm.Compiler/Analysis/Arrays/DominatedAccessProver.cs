// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IDominatedAccessProver
{
    // Across blocks: a slot never stored or exposed keeps the reference an earlier access checked for null, so an
    // access in a block dominated by one holding such an access skips its null check, and one whose index slot is
    // stable too skips both checks when a dominating block accessed the same element.
    void Prove(ControlFlowGraph graph, ArrayAccessFacts facts);
}

internal sealed class DominatedAccessProver(IControlFlowDominanceAnalyzer dominance) : IDominatedAccessProver
{
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ??
        throw new ArgumentNullException(nameof(dominance));

    public void Prove(ControlFlowGraph graph, ArrayAccessFacts facts)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(facts);
        if (facts.Unproven.Count == 0 && facts.UnprovenPairs.Count == 0)
        {
            return;
        }
        var dominators = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        // A proven element is also proven non-null.
        foreach (var (block, offset, array, index) in facts.UnprovenPairs)
        {
            if (facts.PairBlocks[(array, index)].Any(other => other != block && dominators[block].Contains(other)))
            {
                facts.CheckedAccesses.Add(offset);
            }
        }
        foreach (var (block, offset, array) in facts.Unproven)
        {
            // A direct call's object may be one no access checked anywhere.
            if (!facts.CheckedAccesses.Contains(offset) && facts.AccessedBlocks.TryGetValue(array, out var blocks) &&
                blocks.Any(other => other != block && dominators[block].Contains(other)))
            {
                facts.NonNull.Add(offset);
            }
        }
    }
}
