// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IArrayIndexBoundSolver
{
    // The bounds that hold where each reached block starts, on every path to it: the greatest solution of In(b) = the
    // intersection, over b's predecessors p, of In(p) less the bounds on the slots p stores, plus the bound p's branch
    // gives along the edge to b.
    IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Solve(
        ControlFlowGraph graph,
        IReadOnlyDictionary<int, ArrayIndexGuard> guards);
}
