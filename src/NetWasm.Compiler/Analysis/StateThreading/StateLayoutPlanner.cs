// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

// Of the points control still goes to, each block's first takes the block's place, and the others follow the method's code,
// or the block found for them, in the order the paths reach them.
internal sealed class StateLayoutPlanner(ICopyPlaceFinder places) : IStateLayoutPlanner
{
    private readonly ICopyPlaceFinder _places = places ?? throw new ArgumentNullException(nameof(places));

    public ImmutableArray<StatePlace> Plan(
        ControlFlowGraph graph, StatePaths paths, IReadOnlyDictionary<StatePoint, StatePoint> destinations)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(destinations);
        var reached = Reached(paths, destinations);
        var places = _places.Find(graph);
        var first = new Dictionary<int, StatePoint>();
        var copies = paths.Order.Where(reached.Contains).Where(point => !first.TryAdd(point.Block, point)).ToLookup(point => places[point.Block]);
        return
        [
            .. graph.Blocks.SelectMany(block => copies[block.Index].Select(static copy => new StatePlace(Block: null, copy))
                .Prepend(new StatePlace(block, first.GetValueOrDefault(block.Index)))),
            .. copies[null].Select(static copy => new StatePlace(Block: null, copy) { AtEnd = true }),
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
