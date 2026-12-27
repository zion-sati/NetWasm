// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.BlockLayout;

internal static class BlockLayoutRewriterFactory
{
    public static BlockLayoutRewriter Create(IControlFlowGraphBuilder graphs, IControlFlowDominanceAnalyzer dominance) =>
        new(graphs, new RegionBlockOrderPlanner(new BlockOrderPlanner(dominance, new LoopNestForestBuilder()), new RegionSpanFinder()),
            new OrderedBlockWriter(new BranchInverter()));
}
