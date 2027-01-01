// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

using static ControlFlowTestSupport;

public sealed class BlockRangeStructurerTests
{
    private static readonly StructuredSequenceDraft Dispatched = new([new StructuredDispatcherDraft(null, [], [])]);
    private static readonly StructuredSequenceDraft Labeled = new([]);

    [Fact]
    public void ARangesBlocksAreStructuredFromItsFirstInALabelScopeOfTheirOwn()
    {
        var state = State();
        var builder = new Builder(StructuredSequenceDraft.Empty);
        var scope = state.LabelScope;

        var sequence = new BlockRangeStructurer(builder).Structure(state, 0, 4);

        Assert.Same(StructuredSequenceDraft.Empty, sequence);
        Assert.Equal(Block(state, 0), builder.Start);
        Assert.Null(builder.Stop);
        Assert.Equal([0, 2, 3], Offsets(state, builder.Allowed));
        Assert.NotEqual(scope, builder.Scope);
        Assert.Equal(scope, state.LabelScope);
    }

    [Theory]
    [InlineData(null, new[] { 2, 3 })]
    [InlineData(3, new[] { 2 })]
    public void AContinuationsBlocksAreThoseItsEntryReachesInTheRangeBeforeTheJoin(int? join, int[] blocks)
    {
        var state = State();
        var builder = new Builder(StructuredSequenceDraft.Empty);
        var scope = state.LabelScope;

        new BlockRangeStructurer(builder, new Reducible(Labeled)).Structure(state, entry: 2, start: 0, end: 4,
            join is int met ? Block(state, met) : null);

        Assert.Equal(Block(state, 2), builder.Start);
        Assert.Equal(join is int stop ? Block(state, stop) : null, builder.Stop);
        Assert.Equal(blocks, Offsets(state, builder.Allowed));
        Assert.NotEqual(scope, builder.Scope);
        Assert.Equal(scope, state.LabelScope);
    }

    [Fact]
    public void AContinuationsBlocksInALoopEndAtItsLabels()
    {
        var state = ExceptionGroups.ExceptionGroupFixtures.State([(2, 3), (3, 4), (4, 5), (3, 6), (6, 7), (2, 8)]);
        state.LoopContinueTargets.Push(9);
        state.LoopContinueTargets.Push(4);
        state.LoopExitTargets.Push(8);
        state.LoopExitTargets.Push(6);
        var builder = new Builder(StructuredSequenceDraft.Empty);

        new BlockRangeStructurer(builder).Structure(state, entry: 2, start: 0, end: 10, join: null);

        Assert.Equal([2, 3, 8], builder.Allowed!.Order());
    }

    [Fact]
    public void ADispatchedRangeIsLabeledInsteadWhenItCanBe()
    {
        var state = State();
        var reducible = new Reducible(Labeled);

        Assert.Same(Labeled, new BlockRangeStructurer(new Builder(Dispatched), reducible).Structure(state, 0, 4));

        Assert.Equal(Block(state, 0), reducible.Range!.Entry);
        Assert.Equal([0, 2, 3], Offsets(state, reducible.Range.Blocks));
    }

    [Fact]
    public void ADispatchedRangeThatCannotBeLabeledStaysDispatched()
    {
        Assert.Same(Dispatched, new BlockRangeStructurer(new Builder(Dispatched)).Structure(State(), 0, 4));
        Assert.Same(Dispatched, new BlockRangeStructurer(new Builder(Dispatched), new Reducible(null)).Structure(State(), 0, 4));
    }

    [Fact]
    public void ARangeWithoutADispatcherIsNotLabeled()
    {
        var reducible = new Reducible(Labeled);

        Assert.Same(StructuredSequenceDraft.Empty,
            new BlockRangeStructurer(new Builder(StructuredSequenceDraft.Empty), reducible).Structure(State(), 0, 4));

        Assert.Null(reducible.Range);
    }

    [Fact]
    public void ARangeThatHoldsAnotherRegionIsNotLabeled()
    {
        var reducible = new Reducible(Labeled);

        Assert.Same(Dispatched, new BlockRangeStructurer(new Builder(Dispatched), reducible).Structure(State(), 0, 6));

        Assert.Null(reducible.Range);
    }

    // What is laid out as a whole has no dispatcher left.
    [Fact]
    public void TheDispatchersThatStayAreLaidOutOneByOne()
    {
        var labels = new Labels();
        var state = State();

        Assert.Same(Labels.Laid, new BlockRangeStructurer(new Builder(Dispatched), new Reducible(null), labels).Structure(state, 0, 4));
        Assert.Same(Labels.Laid, new BlockRangeStructurer(new Builder(Dispatched), new Reducible(Labeled), labels).Structure(state, 2, 0, 4, null));
        Assert.Equal([Dispatched, Dispatched], labels.Asked);
        Assert.Same(Labeled, new BlockRangeStructurer(new Builder(Dispatched), new Reducible(Labeled), labels).Structure(state, 0, 4));
        Assert.Equal(2, labels.Asked.Count);
    }

    private sealed class Labels : IDispatcherLabeler
    {
        public static StructuredSequenceDraft Laid { get; } = new([]);

        public List<StructuredSequenceDraft> Asked { get; } = [];

        public StructuredSequenceDraft Label(ValidatedControlFlowGraph validated, StructuredSequenceDraft sequence)
        {
            Asked.Add(sequence);
            return Laid;
        }
    }

    [Fact]
    public void AFailedBuildLeavesItsLabelScope()
    {
        var state = State();
        var scope = state.LabelScope;

        Assert.Throws<InvalidOperationException>(() => new BlockRangeStructurer(new Builder(null)).Structure(state, 0, 4));

        Assert.Equal(scope, state.LabelScope);
    }

    [Fact]
    public void RejectsAMissingBuilder() => Assert.Throws<ArgumentNullException>(() => new BlockRangeStructurer(null!));

    // try { 0: if (arg) goto 3; 2: nop; 3: leave 6 } finally { 4: nop; 5: endfinally } 6: return
    private static ControlFlowStructuringState State() => new(Validate(Body(CliValueKind.Void, 1, [],
        I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
        I(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(3)),
        I(2, CilOperation.Nop),
        I(3, CilOperation.Leave, new CilOperand.BranchTarget(6)),
        I(4, CilOperation.Nop),
        I(5, CilOperation.EndFinally),
        I(6, CilOperation.Return)) with
    {
        ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 4, 4, 2, null, null)],
    }));

    private static int Block(ControlFlowStructuringState state, int offset) => state.Graph.GetBlockAtOffset(offset).Index;

    private static int[] Offsets(ControlFlowStructuringState state, ImmutableHashSet<int> blocks) =>
        [.. blocks.Select(block => state.Graph.GetBlock(block).StartOffset).Order()];

    // Builds the one sequence, or fails when there is none; what it was asked is kept.
    private sealed class Builder(StructuredSequenceDraft? sequence) : SynchronousStructuredControlFlowBuilder
    {
        public int? Start { get; private set; }
        public ImmutableHashSet<int> Allowed { get; private set; } = [];
        public int Scope { get; private set; }
        public int? Stop { get; private set; }

        public override StructuredSequenceDraft Build(ControlFlowStructuringState state, int? start, int? stop,
            ImmutableHashSet<int> allowed, HashSet<int> path)
        {
            Assert.Empty(path);
            (Start, Allowed, Scope, Stop) = (start, allowed, state.LabelScope, stop);
            return sequence ?? throw new InvalidOperationException();
        }

        public override StructuredDispatcherDraft Build(ControlFlowStructuringState state, int? entry,
            ImmutableHashSet<int> component, ImmutableHashSet<int> allowed, int? exitStop, HashSet<int> path) =>
            throw new InvalidOperationException();
    }

    private sealed class Reducible(StructuredSequenceDraft? sequence) : IReducibleControlFlowStructurer
    {
        public StructuringRange? Range { get; private set; }

        public StructuredSequenceDraft? Structure(ValidatedControlFlowGraph validated, StructuringRange? range = null)
        {
            Range = range;
            return sequence;
        }
    }
}
