// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IFiniteBodyProver
{
    // Whether every loop of the body the graph was built from finishes, so a run of the body that neither calls nor
    // throws ends.
    bool Finishes(ValidatedControlFlowGraph validated);
}

// A body without loops finishes. One with loops finishes when its graph is reducible (an irreducible graph has cycles
// without a header, which no loop proof covers) and every loop of its nesting forest finishes within the loop finish
// reader's budget: a loop with more levels of loops inside it than the budget is not proven.
//
// Cost: one dominator tree and one loop nesting forest, then the loop finish reader's walks, all linear in the body's
// blocks within the budget.
internal sealed class FiniteBodyProver(
    IControlFlowDominanceAnalyzer dominance,
    ILoopNestForestBuilder forests,
    ILoopFinishReader loopFinishes,
    ILoopMethodBuilder methods) : IFiniteBodyProver
{
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly ILoopNestForestBuilder _forests = forests ?? throw new ArgumentNullException(nameof(forests));
    private readonly ILoopFinishReader _loopFinishes = loopFinishes ?? throw new ArgumentNullException(nameof(loopFinishes));
    private readonly ILoopMethodBuilder _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public bool Finishes(ValidatedControlFlowGraph validated)
    {
        ArgumentNullException.ThrowIfNull(validated);
        var graph = validated.Graph;
        var dominators = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        if (_forests.Build(graph, dominators) is not { } forest) return false;
        if (forest.Nests.IsEmpty) return true;
        var method = _methods.Build(graph, dominators, validated.InstructionEntryStacks);
        var finishes = _loopFinishes.Read(method, validated, forest);
        return forest.Nests.All(nest => finishes.TryGetValue(nest.Header, out var finish) && finish.Finishes);
    }
}
