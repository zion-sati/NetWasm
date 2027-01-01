// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.DispatcherLabels;

using static ControlFlowTestSupport;

public sealed class LabeledDispatcherBuilderTests
{
    private static readonly StructuringRange Range = new(4, [4, 5]) { Exits = [LoopWithExits.At(6)] };
    private static readonly StructuredSequenceDraft Layout = new([LoopWithExits.Block(0)]);
    private static readonly StructuredSequenceDraft Placed = new([LoopWithExits.Block(2)]);

    // The exit whose code is part of the range has no place of its own.
    [Fact]
    public void TheRangeIsLaidOutAndTheExitsThatEndItTakeTheirPlaces()
    {
        var parts = new Parts();
        var dispatcher = LoopWithExits.Dispatcher(0, LoopWithExits.Block(6));
        var ending = Assert.Single(dispatcher.Exits);
        dispatcher = dispatcher with { Exits = [new(LoopWithExits.At(5), Layout), ending] };

        var labeled = parts.Create().Build(LoopWithExits.Graph, dispatcher);

        Assert.Same(dispatcher, parts.Asked);
        Assert.Same(Range, parts.Structured);
        Assert.Same(Layout, parts.Searched);
        Assert.Same(Layout, parts.PlacedIn);
        Assert.Equal([ending], parts.PlacedExits);
        Assert.Equal(77, parts.End);
        Assert.Equal(77, labeled!.NextBlock);
        Assert.Equal(4, labeled.OriginBlock);
        Assert.Same(Placed, labeled.Body);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADispatcherThatLabelsCannotLayOutStays(bool hasRange)
    {
        var parts = new Parts { Found = hasRange ? Range : null, Laid = null };

        Assert.Null(parts.Create().Build(LoopWithExits.Graph, LoopWithExits.Dispatcher(0)));

        Assert.Equal(hasRange, parts.Structured is not null);
        Assert.Null(parts.Searched);
        Assert.Null(parts.PlacedIn);
    }

    [Fact]
    public void RejectsWhatIsMissing()
    {
        var parts = new Parts();

        Assert.Equal("ranges", Assert.Throws<ArgumentNullException>(() => new LabeledDispatcherBuilder(null!, parts, parts, parts)).ParamName);
        Assert.Equal("layouts", Assert.Throws<ArgumentNullException>(() => new LabeledDispatcherBuilder(parts, null!, parts, parts)).ParamName);
        Assert.Equal("places", Assert.Throws<ArgumentNullException>(() => new LabeledDispatcherBuilder(parts, parts, null!, parts)).ParamName);
        Assert.Equal("labels", Assert.Throws<ArgumentNullException>(() => new LabeledDispatcherBuilder(parts, parts, parts, null!)).ParamName);
        Assert.Throws<ArgumentNullException>(() => parts.Create().Build(null!, LoopWithExits.Dispatcher(0)));
        Assert.Throws<ArgumentNullException>(() => parts.Create().Build(LoopWithExits.Graph, null!));
    }

    private sealed class Parts : IDispatcherRangeFinder, IReducibleControlFlowStructurer, IDispatcherExitPlacer, IFreeLabelFinder
    {
        public StructuringRange? Found { get; init; } = Range;

        public StructuredSequenceDraft? Laid { get; init; } = Layout;

        public StructuredDispatcherDraft? Asked { get; private set; }

        public StructuringRange? Structured { get; private set; }

        public StructuredSequenceDraft? Searched { get; private set; }

        public StructuredSequenceDraft? PlacedIn { get; private set; }

        public ImmutableArray<StructuredDispatcherExitDraft> PlacedExits { get; private set; }

        public int End { get; private set; }

        public LabeledDispatcherBuilder Create() => new(this, this, this, this);

        StructuringRange? IDispatcherRangeFinder.Find(ControlFlowGraph graph, StructuredDispatcherDraft dispatcher)
        {
            Assert.Same(LoopWithExits.Graph.Graph, graph);
            Asked = dispatcher;
            return Found;
        }

        public StructuredSequenceDraft? Structure(ValidatedControlFlowGraph validated, StructuringRange? range = null)
        {
            Assert.Same(LoopWithExits.Graph, validated);
            Structured = range;
            return Laid;
        }

        int IFreeLabelFinder.Find(ControlFlowGraph graph, StructuredSequenceDraft sequence)
        {
            Searched = sequence;
            return 77;
        }

        StructuredSequenceDraft IDispatcherExitPlacer.Place(
            StructuredSequenceDraft range,
            ImmutableArray<StructuredDispatcherExitDraft> exits,
            int end)
        {
            (PlacedIn, PlacedExits, End) = (range, exits, end);
            return Placed;
        }
    }
}
