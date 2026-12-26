// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A loop that sets the state but leaves the test to code after it, as a sort's inner loop sets its swapped flag, gains
// nothing in an iteration from knowing the state. Split, it would go from one copy into the middle of another, where its
// counter starts at no known value and the loop's own optimizations no longer apply. A copy a state never leaves is a
// whole loop, and a loop that tests the state is the machine's own.
internal sealed class UntestedLoopVerifier(IControlFlowNaturalLoopAnalyzer loops) : IUntestedLoopVerifier
{
    private readonly IControlFlowNaturalLoopAnalyzer _loops = loops ?? throw new ArgumentNullException(nameof(loops));

    public bool Verify(ControlFlowGraph graph, StatePaths paths)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(paths);
        return _loops.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks).All(loop =>
            !Splits(paths, [.. paths.Order.Where(point => loop.Contains(point.Block))]));
    }

    // Whether paths inside a loop join two points of one of its blocks, and none of its points tests the state.
    private static bool Splits(StatePaths paths, HashSet<StatePoint> points)
    {
        if (points.DistinctBy(static point => point.Block).Count() == points.Count || points.Any(point => paths.Paths[point].Decided))
        {
            return false;
        }
        var joined = points.SelectMany(point => new[] { paths.Paths[point].Taken, paths.Paths[point].Next }
                .OfType<StatePoint>().Where(points.Contains).SelectMany(next => new[] { (From: point, To: next), (From: next, To: point) }))
            .ToLookup(static edge => edge.From, static edge => edge.To);
        var seen = new HashSet<StatePoint>();
        foreach (var start in points)
        {
            var blocks = new HashSet<int>();
            var pending = new Stack<StatePoint>([start]);
            while (pending.TryPop(out var point))
            {
                if (!seen.Add(point)) continue;
                if (!blocks.Add(point.Block)) return true;
                foreach (var next in joined[point]) pending.Push(next);
            }
        }
        return false;
    }
}
