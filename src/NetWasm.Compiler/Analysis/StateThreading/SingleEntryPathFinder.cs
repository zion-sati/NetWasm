// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structuring;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A machine that goes through its sources in turn, as Union's iterator does, leaves a loop for each once its state is followed, and the
// loop of the last one is entered twice: after the element its source starts with, and from the loop before it. The code between
// the two is copied for one of them, which leaves a loop entered at one block. Where that takes too much code, the paths stay as found.
internal sealed class SingleEntryPathFinder(IStatePathFinder paths, IIrreducibleCycleSplitter cycles) : IStatePathFinder
{
    private readonly IStatePathFinder _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly IIrreducibleCycleSplitter _cycles = cycles ?? throw new ArgumentNullException(nameof(cycles));

    public StatePaths? Find(StateThreadedMethod method, int instructionLimit) =>
        _paths.Find(method, instructionLimit) is { } found
            ? Split(found) is { } split && split.Order.Sum(point => split.Paths[point].Instructions.Length) <= instructionLimit ? split : found
            : null;

    private StatePaths? Split(StatePaths found)
    {
        // The nodes are the points in their order, after one that leads to each point the method is entered at.
        var nodes = found.Order.Select(static (point, position) => (point, position)).ToDictionary(static pair => pair.point, static pair => pair.position + 1);
        var steps = found.Order.Select(point => found.Paths[point]).ToArray();
        if (_cycles.Split(new(0,
            [[.. found.Entries.Select(entry => nodes[entry])], .. steps.Select(step => Following(step).Select(next => nodes[next]).ToImmutableArray())],
            [0, .. steps.Select(static step => step.Instructions.Length)],
            [.. Enumerable.Repeat(false, steps.Length + 1)])) is not { } split || split.Origins.Length == steps.Length + 1)
        {
            return null;
        }

        StatePoint Point(int node) => split.Origins[node] is var origin && origin == node ? found.Order[node - 1] : found.Order[origin - 1] with { Copy = node };
        var paths = Enumerable.Range(1, split.Origins.Length - 1).ToDictionary(Point, node =>
        {
            var step = steps[split.Origins[node] - 1];
            var next = new Queue<StatePoint>(split.Successors[node].Select(Point));
            return step with { Taken = step.Taken is null ? null : next.Dequeue(), Next = step.Next is null ? null : next.Dequeue() };
        });
        ImmutableArray<StatePoint> entries = [.. split.Successors[0].Select(Point)];
        return new(entries, paths, InOrder(entries, paths));
    }

    // What a point goes on to comes right after it, so a copy stands where its way in came from.
    private static ImmutableArray<StatePoint> InOrder(ImmutableArray<StatePoint> entries, Dictionary<StatePoint, StatePath> paths)
    {
        var order = ImmutableArray.CreateBuilder<StatePoint>();
        var reached = new HashSet<StatePoint>();
        var pending = new Stack<StatePoint>(entries.Reverse());
        while (pending.TryPop(out var point))
        {
            if (!reached.Add(point)) continue;
            order.Add(point);
            foreach (var next in Following(paths[point])) pending.Push(next);
        }

        return order.ToImmutable();
    }

    private static IEnumerable<StatePoint> Following(StatePath step) => new[] { step.Taken, step.Next }.OfType<StatePoint>();
}
