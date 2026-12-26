// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A block a region keeps in place runs for one state only, since a copy would lie elsewhere. And some path must still
// enter each protected block that one did, which would otherwise be left empty.
internal sealed class RegionPathVerifier(IRegionBoundBlockFinder blocks) : IRegionPathVerifier
{
    private readonly IRegionBoundBlockFinder _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));

    public bool Verify(ControlFlowGraph graph, StatePaths paths)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(paths);
        var bound = _blocks.Find(graph);
        var entered = new HashSet<int>();
        return paths.Order.All(point => entered.Add(point.Block) || !bound[point.Block]) &&
            graph.ProtectedEntries.Where(graph.ReachableBlocks.Contains).All(entered.Contains);
    }
}
