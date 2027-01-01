// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.DispatcherLabels;

using static ControlFlowTestSupport;

public sealed class DispatcherLabelerTests
{
    private static readonly StructuredDispatcherDraft First = LoopWithExits.Dispatcher(0, LoopWithExits.Block(6));
    private static readonly StructuredDispatcherDraft Kept = LoopWithExits.Dispatcher(null, LoopWithExits.Block(6));
    private static readonly StructuredLabeledBlockDraft Labeled = new(90, new([LoopWithExits.Block(6)]));

    [Fact]
    public void ASequenceWithoutADispatcherStays()
    {
        var builder = new Builder(_ => Labeled);
        var sequence = new StructuredSequenceDraft([LoopWithExits.Block(0)]);

        Assert.Same(sequence, new DispatcherLabeler(builder).Label(LoopWithExits.Graph, sequence));

        Assert.Empty(builder.Asked);
    }

    [Fact]
    public void EachDispatcherIsLaidOutThatCanBe()
    {
        var builder = new Builder(dispatcher => dispatcher.EntryBlock is null ? null : Labeled);

        var labeled = new DispatcherLabeler(builder).Label(LoopWithExits.Graph,
            new([First, new StructuredLabeledBlockDraft(3, new([Kept, First])), LoopWithExits.Block(0)]));

        Assert.Collection(labeled.Regions,
            region => Assert.Same(Labeled, region),
            region => Assert.Collection(Assert.IsType<StructuredLabeledBlockDraft>(region).Body.Regions,
                kept => Assert.Null(Assert.IsType<StructuredDispatcherDraft>(kept).EntryBlock),
                inner => Assert.Same(Labeled, inner)),
            region => Assert.Equal(LoopWithExits.Block(0), region));
        Assert.All(builder.Graphs, graph => Assert.Same(LoopWithExits.Graph, graph));
    }

    [Fact]
    public void ADispatcherInAnothersExitIsLaidOutFirst()
    {
        var builder = new Builder(_ => Labeled);

        new DispatcherLabeler(builder).Label(LoopWithExits.Graph, new([LoopWithExits.Dispatcher(0, First)]));

        Assert.Equal(2, builder.Asked.Count);
        Assert.Same(Labeled, Assert.Single(Assert.Single(builder.Asked[1].Exits).Body.Regions));
    }

    [Fact]
    public void RejectsWhatIsMissing()
    {
        var labeler = new DispatcherLabeler(new Builder(_ => null));

        Assert.Throws<ArgumentNullException>(() => new DispatcherLabeler(null!));
        Assert.Throws<ArgumentNullException>(() => labeler.Label(null!, StructuredSequenceDraft.Empty));
        Assert.Throws<ArgumentNullException>(() => labeler.Label(LoopWithExits.Graph, null!));
    }

    private sealed class Builder(Func<StructuredDispatcherDraft, StructuredLabeledBlockDraft?> build) : ILabeledDispatcherBuilder
    {
        public List<StructuredDispatcherDraft> Asked { get; } = [];

        public List<ValidatedControlFlowGraph> Graphs { get; } = [];

        public StructuredLabeledBlockDraft? Build(ValidatedControlFlowGraph validated, StructuredDispatcherDraft dispatcher)
        {
            Asked.Add(dispatcher);
            Graphs.Add(validated);
            return build(dispatcher);
        }
    }
}
