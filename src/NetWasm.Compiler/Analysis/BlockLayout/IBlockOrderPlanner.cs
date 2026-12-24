// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.BlockLayout;

internal interface IBlockOrderPlanner
{
    // The reachable blocks in the order to write them, the entry first, or null where the graph is irreducible.
    ImmutableArray<int>? Plan(ControlFlowGraph graph);
}
