// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.CallLifetimes.Planning;

internal sealed class CallLifetimeFlowSolver(
    ILiveLocalTransfer live,
    ILocalOriginTransfer origins) : ICallLifetimeFlowSolver
{
    private readonly ILiveLocalTransfer _live =
        live ?? throw new ArgumentNullException(nameof(live));
    private readonly ILocalOriginTransfer _origins =
        origins ?? throw new ArgumentNullException(nameof(origins));

    public CallLifetimeFlow Solve(LoopedBody body, ImmutableHashSet<int> candidates)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(candidates);
        var graph = body.Graph;
        var liveIn = EmptySets(graph);
        var liveOut = EmptySets(graph);
        bool changed;
        do
        {
            changed = false;
            foreach (var index in graph.ReachableBlocks.OrderDescending())
            {
                var live = new HashSet<int>();
                foreach (var successor in graph.Successors[index])
                {
                    live.UnionWith(liveIn[successor]);
                }
                changed |= Replace(liveOut, index, live);
                foreach (var instruction in graph.GetBlock(index).Instructions.Reverse())
                {
                    _live.Transfer(instruction, candidates, live);
                }
                changed |= Replace(liveIn, index, live);
            }
        } while (changed);

        // Track whether a local's current value can originate in a loop. A
        // later assignment outside a loop kills that provenance. Union at a
        // join safely includes zero-trip paths without changing their values.
        var reaching = EmptySets(graph);
        var originsIn = EmptySets(graph);
        do
        {
            changed = false;
            foreach (var index in graph.ReachableBlocks.Order())
            {
                var origins = Incoming(graph, reaching, index);
                originsIn[index] = new(origins);
                foreach (var instruction in graph.GetBlock(index).Instructions)
                {
                    _origins.Transfer(instruction, candidates, origins, body.Blocks.Contains(index));
                }
                changed |= Replace(reaching, index, origins);
            }
        } while (changed);
        return new(liveOut, originsIn);
    }

    private static Dictionary<int, HashSet<int>> EmptySets(ControlFlowGraph graph) =>
        graph.ReachableBlocks.ToDictionary(index => index, _ => new HashSet<int>());

    private static HashSet<int> Incoming(
        ControlFlowGraph graph, Dictionary<int, HashSet<int>> outgoing, int index)
    {
        var incoming = new HashSet<int>();
        foreach (var predecessor in graph.Predecessors[index])
        {
            if (outgoing.TryGetValue(predecessor, out var values))
            {
                incoming.UnionWith(values);
            }
        }
        return incoming;
    }

    private static bool Replace(
        Dictionary<int, HashSet<int>> sets, int index, HashSet<int> values)
    {
        if (sets[index].SetEquals(values))
        {
            return false;
        }
        sets[index] = new(values);
        return true;
    }
}
