// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Analysis.GuardedDivisors;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>Proves the divisors a branch on their argument or local has already found non-zero.</summary>
internal interface IGuardedDivisorProver
{
    // The offsets, among the checks', whose divisor cannot be zero.
    ImmutableHashSet<int> Prove(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> checks);
}

// A division whose divisor an argument or local pushes just before it, as `x != 0 && y / x` and `if (n != 0) t / n` are
// compiled, divides by what the slot holds there. A brtrue or brfalse on that slot, ending a block whose non-zero edge
// is the only way into the block it reaches, finds the slot non-zero in every block that block dominates, as long as
// none of those blocks stores to the slot and nothing takes its address: from the last time control took that edge,
// every block on the way to the division is one it dominates. A handler or filter is not on those paths, as control
// enters it from wherever its protected block throws or leaves (a finally runs between a leave and its target), so a
// store inside one rules its slot out too. Ranges cannot say this, as zero lies inside an unsigned or native integer's
// range. One walk of the dominator tree numbers its blocks, so whether a test's blocks store to its slot is a search of
// that slot's sorted stores; a second walk keeps count of the tests on the path. The work is O(n log n) in the body.
internal sealed class GuardedDivisorProver(
    IControlFlowDominanceAnalyzer dominance,
    IDominatorTreeNumberer numberer,
    ISlotStoreFinder stores,
    IGuardTestFinder tests,
    IGuardedCheckFinder guardedChecks) : IGuardedDivisorProver
{
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly IDominatorTreeNumberer _numberer = numberer ?? throw new ArgumentNullException(nameof(numberer));
    private readonly ISlotStoreFinder _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    private readonly IGuardTestFinder _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly IGuardedCheckFinder _guardedChecks = guardedChecks ?? throw new ArgumentNullException(nameof(guardedChecks));

    public ImmutableHashSet<int> Prove(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> checks)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(checks);
        var graph = controlFlow.Graph;
        var tree = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        var numbering = _numberer.Number(graph, tree);
        var tests = _tests.Find(graph, tree, numbering, _stores.Find(graph, numbering.Enter));
        return tests.Count == 0 ? [] : _guardedChecks.Find(graph, numbering, tests, checks);
    }
}
