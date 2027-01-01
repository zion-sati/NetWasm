// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Where the loop's exits that go on meet: one whose code ends by itself, a throw say, has no block in common with the
// others. A single one that goes on is where they do.
internal sealed class GoingOnExitJoinFinder(
    ISelfContainedWayFinder selfContained,
    ITerminatingExitJoinFinder joins) : ITerminatingExitJoinFinder
{
    private readonly ISelfContainedWayFinder _selfContained =
        selfContained ?? throw new ArgumentNullException(nameof(selfContained));
    private readonly ITerminatingExitJoinFinder _joins = joins ?? throw new ArgumentNullException(nameof(joins));

    public int? Find(ControlFlowGraph graph, IReadOnlyCollection<int> exits, ImmutableHashSet<int> loop,
        ImmutableHashSet<int> allowed)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(exits);
        ArgumentNullException.ThrowIfNull(loop);
        ArgumentNullException.ThrowIfNull(allowed);
        var alone = _selfContained.Find(graph, exits, block => allowed.Contains(block) && !loop.Contains(block));
        var goingOn = exits.Where(exit => !alone.Contains(exit)).ToArray();
        return goingOn.Length switch
        {
            0 => null,
            1 => goingOn[0],
            _ => _joins.Find(graph, goingOn, loop, allowed),
        };
    }
}
