// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.DispatcherLabels;

using static ControlFlowTestSupport;

public sealed class DispatcherRangeFinderTests
{
    private static readonly ControlFlowGraph Graph = LoopWithExits.Graph.Graph;

    [Fact]
    public void TheExitsThatLeaveEndTheBlocks()
    {
        var parts = new Parts();

        var range = parts.Create().Find(Graph, LoopWithExits.Dispatcher(0));

        Assert.Equal(LoopWithExits.At(0), range!.Entry);
        Assert.Equal(LoopWithExits.Loop, range.Blocks.Order());
        Assert.Equal([LoopWithExits.At(6)], range.Exits);
        Assert.Equal(LoopWithExits.Loop, parts.Blocks!.Order());
    }

    // Blocks 0 and 2 are the dispatcher's; 3 and 5 are an exit that goes back to 0 and leaves for 6 or for no exit.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnExitThatGoesBackIsPartOfTheBlocks(bool leavesForAnExit)
    {
        var back = new StructuredSequenceDraft([LoopWithExits.Block(3)]);
        var parts = new Parts { GoingBack = back, Held = [LoopWithExits.At(3), LoopWithExits.At(5)] };
        var dispatcher = LoopWithExits.Dispatcher(0);
        dispatcher = dispatcher with
        {
            Blocks = [.. dispatcher.Blocks.Take(2)],
            Exits = [new(LoopWithExits.At(3), back), .. leavesForAnExit ? dispatcher.Exits : []],
        };

        var range = parts.Create().Find(Graph, dispatcher);

        Assert.Equal(leavesForAnExit, range is not null);
        if (range is not null)
        {
            Assert.Equal(LoopWithExits.Loop, range.Blocks.Order());
            Assert.Equal([LoopWithExits.At(6)], range.Exits);
        }
    }

    [Theory]
    [InlineData("no entry")]
    [InlineData("enters at an exit")]
    [InlineData("an exit is a block of it")]
    [InlineData("an exit needs it")]
    public void ADispatcherThatNeedsItsTableHasNoRange(string reason)
    {
        var parts = new Parts { Leaving = reason == "an exit needs it" ? DispatcherExitKind.NeedsDispatcher : DispatcherExitKind.Leaves };
        var dispatcher = LoopWithExits.Dispatcher(reason == "no entry" ? null : reason == "enters at an exit" ? 6 : 0);
        if (reason == "an exit is a block of it")
        {
            dispatcher = dispatcher with { Exits = [.. dispatcher.Exits, new(LoopWithExits.At(3), StructuredSequenceDraft.Empty)] };
        }

        Assert.Null(parts.Create().Find(Graph, dispatcher));
    }

    [Fact]
    public void RejectsWhatIsMissing()
    {
        var parts = new Parts();

        Assert.Equal("exits", Assert.Throws<ArgumentNullException>(() => new DispatcherRangeFinder(null!, parts)).ParamName);
        Assert.Equal("sequenceBlocks", Assert.Throws<ArgumentNullException>(() => new DispatcherRangeFinder(parts, null!)).ParamName);
        Assert.Throws<ArgumentNullException>(() => parts.Create().Find(null!, LoopWithExits.Dispatcher(0)));
        Assert.Throws<ArgumentNullException>(() => parts.Create().Find(Graph, null!));
    }

    private sealed class Parts : IDispatcherExitClassifier, ISequenceBlockFinder
    {
        public DispatcherExitKind Leaving { get; init; } = DispatcherExitKind.Leaves;

        public StructuredSequenceDraft? GoingBack { get; init; }

        public ImmutableHashSet<int> Held { get; init; } = [];

        public DispatcherRangeFinder Create() => new(this, this);

        public IReadOnlySet<int>? Blocks { get; private set; }

        public DispatcherExitKind Classify(StructuredSequenceDraft exit, IReadOnlySet<int> blocks)
        {
            Blocks = blocks;
            return ReferenceEquals(exit, GoingBack) ? DispatcherExitKind.GoesBack : Leaving;
        }

        public IReadOnlySet<int> Find(StructuredSequenceDraft sequence)
        {
            Assert.Same(GoingBack, sequence);
            return Held;
        }
    }
}
