// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Where the other ways meet doesn't depend on such a one. All are followed a step at a time together, and only while two
// or more run on that haven't met: following each to its end would cost each of a row of protected blocks a walk over the
// rest of the method.
internal sealed class SelfContainedWayFinder : ISelfContainedWayFinder
{
    public ImmutableHashSet<int> Find(ControlFlowGraph graph, IReadOnlyCollection<int> entries, Func<int, bool> isCode)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(isCode);
        Way[] ways = [.. entries.Distinct().Where(isCode).Select(static entry => new Way(entry, [entry], [entry]))];
        var before = 0;
        while (RunningOn(ways) is { Length: > 1 } runningOn && !HaveMet(runningOn, anyEnded: runningOn.Length != before))
        {
            before = runningOn.Length;
            ways = [.. ways.Select(way => Step(graph, way, isCode))];
        }
        return [.. ways
            .Where(way => way.Next.Count == 0 && way.EndsByItself &&
                ways.All(other => other.Entry == way.Entry || !other.Seen.Overlaps(way.Seen)))
            .Select(static way => way.Entry)];
    }

    private static Way[] RunningOn(Way[] ways) => [.. ways.Where(static way => way.Next.Count > 0)];

    // All have come to one block: with the last step, or before that where one that hadn't come there has ended since.
    private static bool HaveMet(Way[] runningOn, bool anyEnded) =>
        (anyEnded ? runningOn[0].Seen : runningOn.SelectMany(static way => way.Next))
        .Any(block => runningOn.All(way => way.Seen.Contains(block)));

    private static Way Step(ControlFlowGraph graph, Way way, Func<int, bool> isCode)
    {
        var next = new List<int>();
        var endsByItself = way.EndsByItself;
        foreach (var block in way.Next)
        {
            // An exception that passes the code's end is an end too, as a leave is. A branch out of it goes on elsewhere.
            endsByItself &= graph.Successors[block].All(isCode) || graph.GetBlock(block).Terminator.Operation == CilOperation.Leave;
            next.AddRange(graph.Successors[block]
                .Concat(graph.ExceptionalSuccessors[block])
                .Concat(graph.FinallySuccessors[block])
                .Where(successor => isCode(successor) && way.Seen.Add(successor)));
        }
        return way with { Next = next, EndsByItself = endsByItself };
    }

    // The blocks of an entry's code seen so far, and those of them the last step came to.
    private sealed record Way(int Entry, HashSet<int> Seen, List<int> Next)
    {
        public bool EndsByItself { get; init; } = true;
    }
}
