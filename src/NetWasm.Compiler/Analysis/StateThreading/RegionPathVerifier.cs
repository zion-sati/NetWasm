// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

// The code of a block a region keeps in place cannot be copied, since a copy would lie elsewhere. A point the state left no
// instruction needs none. And some path must still enter each protected block that one did, which would otherwise be left
// empty.
internal sealed class RegionPathVerifier(
    IRegionBoundBlockFinder blocks,
    IStateDestinationResolver destinations,
    IStateLayoutPlanner layouts) : IRegionPathVerifier
{
    private readonly IRegionBoundBlockFinder _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));
    private readonly IStateDestinationResolver _destinations = destinations ?? throw new ArgumentNullException(nameof(destinations));
    private readonly IStateLayoutPlanner _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public bool Verify(ControlFlowGraph graph, StatePaths paths)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(paths);
        var bound = _blocks.Find(graph);
        var entered = paths.Order.Select(static point => point.Block).ToHashSet();
        return graph.ProtectedEntries.Where(graph.ReachableBlocks.Contains).All(entered.Contains) &&
            _layouts.Plan(graph, paths, _destinations.Resolve(graph, paths))
                .All(place => place is not { Block: null, Point: { } copied } || !bound[copied.Block]);
    }
}
