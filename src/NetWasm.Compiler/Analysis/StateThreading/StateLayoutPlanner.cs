// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

// Of the points control still goes to, each block's first takes the block's place, and the others follow the method's code
// in the order the paths reach them.
internal sealed class StateLayoutPlanner : IStateLayoutPlanner
{
    public ImmutableArray<StatePlace> Plan(
        ControlFlowGraph graph, StatePaths paths, IReadOnlyDictionary<StatePoint, StatePoint> destinations)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(destinations);
        var reached = Reached(paths, destinations);
        var first = new Dictionary<int, StatePoint>();
        var copies = paths.Order.Where(reached.Contains).Where(point => !first.TryAdd(point.Block, point)).ToArray();
        return
        [
            .. graph.Blocks.Select(block => new StatePlace(block, first.GetValueOrDefault(block.Index))),
            .. copies.Select(static copy => new StatePlace(Block: null, copy)),
        ];
    }

    private static HashSet<StatePoint> Reached(StatePaths paths, IReadOnlyDictionary<StatePoint, StatePoint> destinations)
    {
        var reached = paths.Entries.Select(entry => destinations[entry]).ToHashSet();
        var pending = new Stack<StatePoint>(reached);
        while (pending.TryPop(out var point))
        {
            var path = paths.Paths[point];
            foreach (var target in new[] { path.Taken, path.Next })
            {
                if (target is not null && reached.Add(destinations[target])) pending.Push(destinations[target]);
            }
        }
        return reached;
    }
}
