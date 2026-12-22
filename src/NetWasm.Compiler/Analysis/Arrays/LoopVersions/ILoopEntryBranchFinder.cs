// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

internal interface ILoopEntryBranchFinder
{
    // The offsets of the unconditional branches that enter the loop's guard from outside, which a test replaces, or null
    // where it is entered otherwise. The initialization that dominates the guard makes the loop reachable, so it has one.
    ImmutableArray<int>? Find(ControlFlowGraph graph, ArrayLoopInduction loop);
}
