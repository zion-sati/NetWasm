// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

internal interface IPathLocalFinder
{
    // The locals whose every value the instructions from the join to the end store and read themselves, in order: nothing
    // else uses them, and each read comes after a store since the instructions were entered. A copy of the instructions can
    // have others in their place.
    ImmutableArray<int> Find(ControlFlowGraph graph, int join, int end);
}
