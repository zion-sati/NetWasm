// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A point the state left no instruction leads at once to where it goes on. One at a region's start holds the region's
// place, and one that leads into a protected block is what falls into it: a branch there is not valid. Points that only
// lead to each other in a circle are an endless loop, which stays at one of them.
internal sealed class StateDestinationResolver : IStateDestinationResolver
{
    public IReadOnlyDictionary<StatePoint, StatePoint> Resolve(ControlFlowGraph graph, StatePaths paths)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(paths);
        var destinations = new Dictionary<StatePoint, StatePoint>();
        foreach (var start in paths.Order)
        {
            var trail = new HashSet<StatePoint>();
            var point = start;
            while (!destinations.ContainsKey(point) && Onward(graph, point, paths.Paths[point]) is { } next && trail.Add(point)) point = next;
            var destination = destinations.GetValueOrDefault(point, point);
            foreach (var passed in trail) destinations[passed] = destination;
            destinations.TryAdd(point, destination);
        }
        return destinations;
    }

    // Where a point that holds nothing leads, or null for one that stays.
    private static StatePoint? Onward(ControlFlowGraph graph, StatePoint point, StatePath path) =>
        path is { Next: { } next } && path.Instructions.All(static instruction => instruction.Operation == CilOperation.Nop) && !graph.ProtectedEntries.Contains(point.Block) &&
        !graph.HandlerEntries.Contains(point.Block) && !graph.ProtectedEntries.Contains(next.Block)
            ? next
            : null;
}
