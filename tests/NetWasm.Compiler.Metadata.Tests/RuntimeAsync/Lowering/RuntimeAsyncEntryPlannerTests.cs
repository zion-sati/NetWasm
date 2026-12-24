// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncEntryPlannerTests
{
    private readonly RuntimeAsyncEntryPlanner _planner = new();

    private readonly Dictionary<int, CilBodyLabel> _labels = Enumerable.Range(0, 8)
        .ToDictionary(offset => offset, _ => new CilBodyLabel());

    [Fact]
    public void EntersAtTheBodysStartAndAtEachPointsHead()
    {
        var loop = new RuntimeAsyncPoint(2, 4, false, 3);

        var entries = _planner.Plan(Body(Steps()), [loop], Runs(), _labels);

        Assert.Same(_labels[0], entries.Start);
        Assert.Null(entries.BodyEntry);
        Assert.Same(loop, entries.LoopAt[3]);
        Assert.Empty(entries.InnermostStarts);
        Assert.Empty(entries.RunStarts);
        Assert.Empty(entries.NestedRuns);
    }

    [Fact]
    public void EntersAProtectedPointAtTheStartThroughItsEntry()
    {
        var block = new RuntimeAsyncPoint(0, 4, true, 0);

        var entries = _planner.Plan(Body(Steps(), Region(CilExceptionRegionKind.Finally, 0, 5, 5, 1)), [block], Runs(), _labels);

        Assert.Same(block.Entry, entries.Start);
        Assert.Null(entries.BodyEntry);
    }

    // The dispatch, inside the lowering's own protected block, branches before the block rather than into it.
    [Fact]
    public void EntersABodyThatOpensWithAnUndispatchedProtectedBlockBeforeIt()
    {
        var entries = _planner.Plan(Body(Steps(), Region(CilExceptionRegionKind.Finally, 0, 5, 5, 1)), [], Runs(), _labels);

        Assert.NotNull(entries.BodyEntry);
        Assert.Same(entries.BodyEntry, entries.Start);
        Assert.NotSame(_labels[0], entries.Start);
    }

    [Fact]
    public void SendsBranchesBackToNestedStartsToTheInnermostAndMovesTheRegionsThere()
    {
        var outer = new RuntimeAsyncProtectedRun(null, new CilBodyLabel(), [1]);
        var inner = new RuntimeAsyncProtectedRun(null, new CilBodyLabel(), [2, 3]);
        var body = Body(Steps(),
            Region(CilExceptionRegionKind.Finally, 2, 5, 7, 1),
            Region(CilExceptionRegionKind.Finally, 2, 4, 7, 1),
            Region(CilExceptionRegionKind.Finally, 2, 3, 7, 1),
            Region(CilExceptionRegionKind.Finally, 2, 2, 7, 1));
        var runs = Runs().Add(2, [outer, inner]);

        var entries = _planner.Plan(body, [], runs, _labels);

        var innermost = Assert.Single(entries.InnermostStarts);
        Assert.Same(_labels[2], innermost.Key);
        Assert.Equal((inner.Start, 2, 4), innermost.Value);
        Assert.Equal([1, 2, 3], entries.RunStarts.Keys.Order());
        Assert.Same(outer.Start, entries.RunStarts[1]);
        Assert.Same(inner.Start, entries.RunStarts[3]);
        Assert.Same(runs, entries.NestedRuns);
    }

    private static ImmutableDictionary<int, ImmutableArray<RuntimeAsyncProtectedRun>> Runs() =>
        ImmutableDictionary<int, ImmutableArray<RuntimeAsyncProtectedRun>>.Empty;

    private static ImmutableArray<CilInstruction> Steps() => [.. Enumerable.Range(0, 8)
        .Select(offset => new CilInstruction(offset, offset + 1, CilOperation.Nop, new CilOperand.None()))];
}
