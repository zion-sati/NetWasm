// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// The code of continuations, and what it claims.
public sealed class ContinuationBuilderTests
{
    private readonly ControlFlowStructuringState _state = State();
    private readonly RecordingRanges _ranges = new();
    private readonly Loops _loops = new();
    private readonly ExceptionGroupSource _group = Group(Finally(1, 3));

    [Fact]
    public void EveryActorIsNeeded()
    {
        Assert.Throws<ArgumentNullException>("ranges", () => new ContinuationBuilder(null!, _loops, new Blocks()));
        Assert.Throws<ArgumentNullException>("loopContinuations", () => new ContinuationBuilder(_ranges, null!, new Blocks()));
        Assert.Throws<ArgumentNullException>("returnContinuations", () => new ContinuationBuilder(_ranges, _loops, null!));
    }

    [Fact]
    public void AContinuationWithNoEndHasNoCode()
    {
        var continuation = Assert.Single(Build(new ContinuationTarget(6, null, null)));

        Assert.Equal(6, continuation.TargetOffset);
        Assert.Empty(continuation.Body.Regions);
        Assert.Empty(_ranges.Ranges);
    }

    // The group's code ends at 5: code entered at 7 may begin there.
    [Fact]
    public void CodeMayBeginBeforeItsTargetAfterTheGroup()
    {
        var continuations = Build(new(7, null, 9) { Join = 8 }, new(3, null, 8));

        Assert.Equal<(int, int, int, int?)>([(7, 5, 9, 8), (3, 3, 8, null)],
            _ranges.Ranges.Select(range => (range.Entry, range.Start, range.End, range.Join)));
        Assert.Equal([7, 3], continuations.Select(continuation => continuation.TargetOffset));
        Assert.Equal(Code(7).Regions, continuations[0].Body.Regions);
        Assert.Empty(_state.ContinuationOwnedBlocks);
    }

    [Fact]
    public void AContinuationInALoopIsTheLoops()
    {
        var loop = Loop(header: 0, exit: 9, 7);

        var continuation = Assert.Single(Build(new ContinuationTarget(7, loop, 9) { Join = 8 }));

        Assert.Equal(Code(70).Regions, continuation.Body.Regions);
        Assert.Equal([(7, 5, 9, loop, 8)], _loops.Built);
        Assert.Empty(_ranges.Ranges);
    }

    [Fact]
    public void AReturnContinuationOwnsItsBlocks()
    {
        var body = new StructuredSequenceDraft([new StructuredBlockDraft(_state.Graph.GetBlock(8)), new StructuredBlockDraft(_state.Graph.GetBlock(9))]);
        _ranges.Bodies[8] = body;

        Assert.Same(body, Assert.Single(Build(new ContinuationTarget(8, null, 10))).Body);

        Assert.Equal([8, 9], _state.ContinuationOwnedBlocks.Order());
    }

    [Fact]
    public void WhatTheCodeClaimsAtALoopsBoundaryIsUndoneAfterIt()
    {
        _state.BoundaryClaimedBlockBodies.Add(1);
        _ranges.Structuring = state => state.BoundaryClaimedBlockBodies.Add(7);

        Build(new ContinuationTarget(7, null, 9));

        Assert.Equal([1], _state.BoundaryClaimedBlockBodies);
    }

    private StructuredExceptionContinuationDraft[] Build(params ContinuationTarget[] targets) =>
        [.. new ContinuationBuilder(_ranges, _loops, new Blocks()).Build(_state, _group, targets)];

    private sealed class Loops : ILoopContinuationBuilder
    {
        public List<(int Entry, int Start, int End, LoopRegion Loop, int? Join)> Built { get; } = [];

        public StructuredSequenceDraft Build(ControlFlowStructuringState state, int entry, int start, int end, LoopRegion loop, int? join)
        {
            Built.Add((entry, start, end, loop, join));
            return Code(70);
        }
    }

    // Code of blocks alone returns.
    private sealed class Blocks : IReturnContinuationClassifier
    {
        public bool Classify(StructuredSequenceDraft body) => body.Regions.All(region => region is StructuredBlockDraft);
    }
}
