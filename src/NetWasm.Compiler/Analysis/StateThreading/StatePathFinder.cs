// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

// Follows every path from the method's entries, running each block once for each state it is entered with. A state nothing
// reads again is no part of a point, so paths that differ only in it join.
internal sealed class StatePathFinder(IStateEntryFinder entries, IStateLivenessReader liveness, IStateBlockEvaluator blocks) : IStatePathFinder
{
    private readonly IStateEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IStateLivenessReader _liveness = liveness ?? throw new ArgumentNullException(nameof(liveness));
    private readonly IStateBlockEvaluator _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));

    public StatePaths? Find(StateThreadedMethod method, int instructionLimit)
    {
        ArgumentNullException.ThrowIfNull(method);
        var graph = method.Graph;
        var live = _liveness.Read(graph, method.Locals);
        var starts = _entries.Find(method).Select(entry => Point(graph, live, entry.Offset, entry.Values, entry.Stack)).ToImmutableArray();
        var paths = new Dictionary<StatePoint, StatePath>();
        var order = ImmutableArray.CreateBuilder<StatePoint>();
        var pending = new Stack<StatePoint>(starts.Reverse());
        var instructions = 0;
        var decided = false;
        while (pending.TryPop(out var point))
        {
            if (paths.ContainsKey(point)) continue;
            if (_blocks.Evaluate(method, point) is not { } step || (instructions += step.Instructions.Length) > instructionLimit) return null;
            decided |= step.Decided;
            var path = new StatePath(step.Instructions,
                step.Taken is { } taken ? Point(graph, live, taken, step.Values, step.Stack) : null,
                step.Next is { } next ? Point(graph, live, next, step.Values, step.Stack) : null, step.Decided);
            paths.Add(point, path);
            order.Add(point);
            // Where the block goes on to comes right after it, so the code of a copied path stays in a row.
            if (path.Taken is not null) pending.Push(path.Taken);
            if (path.Next is not null) pending.Push(path.Next);
        }
        return decided ? new(starts, paths, order.ToImmutable()) : null;
    }

    private static StatePoint Point(ControlFlowGraph graph, ImmutableArray<ImmutableArray<bool>> live, int offset,
        ImmutableArray<int?> values, ImmutableArray<int?> stack)
    {
        var block = graph.GetBlockAtOffset(offset).Index;
        return new(block, [.. values.Select((value, position) => live[block][position] ? value : null)], stack);
    }
}
