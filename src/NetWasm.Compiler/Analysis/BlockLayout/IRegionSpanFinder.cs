// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.BlockLayout;

internal interface IRegionSpanFinder
{
    // The blocks of each outermost protected block with its handlers, and the block before it, which it is entered from. In
    // order, and none shares a block with another.
    ImmutableArray<BlockSpan> Find(ControlFlowGraph graph);
}
