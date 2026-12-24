// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

// A block ending in a branch on (uint)index < (uint)array.Length, or its reverse, with the index and the array read from
// locals or arguments, bounds the index by the array's length along the edge where that holds: blt.un and bgt.un (length
// first) when taken, bge.un and ble.un (length first) when not. ldlen threw on a null array before the branch, so the
// array is not null there. The operands are int32 or native ints: the validated stack compares a length, converted to
// either, only with another such or, as a native int, with an address, which bounds nothing; a length, below 2^31,
// converts to the same value. A branch whose edges both reach one block bounds nothing.
//
// A bound holds where an instruction starts when it holds along every path to it: the greatest solution of In(b) = the
// intersection, over b's predecessors p, of In(p) less the bounds on the slots p stores, plus the bound p's branch gives
// along the edge to b; within a block, a store ends the bounds on its slot from the next instruction on. The method's
// entry, each handler's first block and each filter's, which no edge enters, begin with none, as control enters a
// handler from wherever its protected block throws or leaves. A leave's edge skips the finally handlers it runs, so their edges
// (FinallyPredecessors) count too: no bound reaches past a finally, which may store either slot. A slot whose address
// the method takes can change without a store instruction, so it bounds nothing; only reached blocks' instructions count.
internal sealed class ArrayIndexBoundsAnalysis(
    IArrayIndexGuardFinder guards,
    IArrayIndexBoundSolver solver,
    IArrayIndexBoundProjector projector) : IArrayIndexBoundsAnalysis
{
    private readonly IArrayIndexGuardFinder _guards = guards ?? throw new ArgumentNullException(nameof(guards));
    private readonly IArrayIndexBoundSolver _solver = solver ?? throw new ArgumentNullException(nameof(solver));
    private readonly IArrayIndexBoundProjector _projector = projector ?? throw new ArgumentNullException(nameof(projector));

    public IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> BoundsAt(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> offsets)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(offsets);
        if (offsets.Count == 0) return new Dictionary<int, ImmutableHashSet<ArrayIndexBound>>();
        var graph = controlFlow.Graph;
        var reached = graph.Blocks.Where(block => graph.ReachableBlocks.Contains(block.Index)).ToArray();
        var guards = _guards.Find(controlFlow, reached);
        var entries = guards.Count == 0
            ? new Dictionary<int, ImmutableHashSet<ArrayIndexBound>>()
            : _solver.Solve(graph, guards);
        return _projector.Project(reached, entries, offsets);
    }
}
