// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Runs a method's blocks over ranges until the states at their entries no longer grow.
internal sealed class IntegerRangeAnalysis(IRangeSlotPlanner slots, IBlockWalker walker, IRangeBlockOrderer order,
    IRangeBlockRunner blocks, IRangeStateJoiner joiner) : IIntegerRangeAnalysis
{
    // Joins into a block's entry before its growing bounds widen, and the
    // widenings to another range's bound before they widen to their limits.
    private const int JoinsBeforeWidening = 2;
    private const int ThresholdWidenings = 4;

    private readonly IRangeSlotPlanner _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly IBlockWalker _walker = walker ?? throw new ArgumentNullException(nameof(walker));
    private readonly IRangeBlockOrderer _order = order ?? throw new ArgumentNullException(nameof(order));
    private readonly IRangeBlockRunner _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));
    private readonly IRangeStateJoiner _joiner = joiner ?? throw new ArgumentNullException(nameof(joiner));

    public IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>> StacksAt(
        ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> offsets)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(offsets);
        var graph = controlFlow.Graph;
        if (_slots.Plan(graph) is not { } plan) return ImmutableDictionary<int, ImmutableArray<IntegerRange?>>.Empty;
        var request = new RangeRunRequest(controlFlow, plan,
            graph.Blocks.ToDictionary(static block => block.StartOffset, static block => block.Index), offsets, []);
        var handlers = graph.MethodBody.ExceptionRegions
            .SelectMany(static region => region.FilterOffset is { } filter ? [region.HandlerOffset, filter] : new[] { region.HandlerOffset })
            .ToHashSet();

        var entries = new Dictionary<int, RangeState>();
        var joins = new Dictionary<int, int>();
        // The places in the order of the blocks to run.
        var pending = new SortedSet<int>();
        var roots = graph.Blocks.Where(block => graph.ReachableBlocks.Contains(block.Index) &&
            (block.Index == graph.Entry.Index || handlers.Contains(block.StartOffset))).ToArray();
        var walk = _walker.Walk(graph, roots.Select(static block => block.Index));
        var order = _order.Order(walk);
        var places = new int[graph.Blocks.Length];
        for (var place = 0; place < order.Length; place++) places[order[place]] = place;
        foreach (var block in roots)
        {
            entries[block.Index] = new(
                [.. plan.Bounds],
                [.. controlFlow.EntryStacks[block.Index].Select(static kind => new RangeValue(IntegerRange.Of(kind), -1))]);
            pending.Add(places[block.Index]);
        }
        while (pending.Count > 0)
        {
            var next = pending.Min;
            pending.Remove(next);
            var index = order[next];
            foreach (var (successor, state) in _blocks.Run(graph.GetBlock(index), entries[index], request))
            {
                if (!entries.TryGetValue(successor, out var previous))
                {
                    entries[successor] = state;
                    pending.Add(places[successor]);
                    continue;
                }
                // Only what comes back around a loop widens: a value entering it from outside grows only as the loop
                // around it repeats, which widens at that loop's own back edge.
                // Every cycle has a back edge, so this ends the analysis.
                var back = walk.BackEdges.Contains((index, successor));
                var count = joins.GetValueOrDefault(successor);
                var widening = !back || count < JoinsBeforeWidening ? RangeWidening.None
                    : count < JoinsBeforeWidening + ThresholdWidenings ? RangeWidening.Thresholds
                    : RangeWidening.Limits;
                var joined = _joiner.Join(previous, state, plan.Bounds, controlFlow.EntryStacks[successor], widening);
                if (previous.Holds(joined)) continue;
                if (back) joins[successor] = count + 1;
                entries[successor] = joined;
                pending.Add(places[successor]);
            }
        }
        return request.Stacks;
    }
}
