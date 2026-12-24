// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.Branching;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching.BranchingGraphs;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching;

// A chain's region, nested or flat.
public sealed class ElseIfChainAssemblerTests
{
    private const int Join = 50;
    private readonly RecordingConditionals _conditionals = new();

    [Fact]
    public void ANestedChainHoldsEachLaterConditionInTheArmThatContinuesIt()
    {
        var state = Conditions(3, CilOperation.BranchIfTrue);

        var first = Assert.IsType<StructuredIfDraft>(Assemble(state, flat: false,
            [Link(state, 0, continuesWhenTrue: true), Link(state, 1, continuesWhenTrue: false), Link(state, 2, continuesWhenTrue: true)],
            [Code(10), Code(11), Code(12)]));

        Assert.Equal(Code(10), first.WhenFalse, Same);
        var second = Assert.IsType<StructuredIfDraft>(Assert.Single(first.WhenTrue.Regions));
        Assert.Equal(Code(11), second.WhenTrue, Same);
        var third = Assert.IsType<StructuredIfDraft>(Assert.Single(second.WhenFalse.Regions));
        Assert.Equal(Code(12), third.WhenFalse, Same);
        Assert.Equal(Code(90, 91), third.WhenTrue, Same);
        Assert.Equal([2, 1, 0], _conditionals.Blocks);
    }

    [Fact]
    public void AFlatChainsBodiesBranchToTheJoinTheyReach()
    {
        var state = Conditions(2, CilOperation.BranchIfTrue);

        var chain = Flat(state, [Link(state, 0, true), Link(state, 1, false, reachesJoin: false)], [Code(10), Code(11)]);

        Assert.Equal([0, 1, 90, 91], chain.Select(Name));
        var (first, second) = ((StructuredIfDraft)chain[0], (StructuredIfDraft)chain[1]);
        Assert.Empty(first.WhenTrue.Regions);
        Assert.Equal([10, 100 + Join], first.WhenFalse.Regions.Select(Name));
        Assert.Equal([11], second.WhenTrue.Regions.Select(Name));
        Assert.Empty(second.WhenFalse.Regions);
        Assert.Equal([1, 0], _conditionals.Blocks);
    }

    // The comparison holds on the true arm; a link that continues there runs its body where it fails.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFlatLinkWhoseBodyRunsWhereItsFloatComparisonFailsHoldsWhatFollows(bool continuesWhenTrue)
    {
        var state = Conditions(2, CilOperation.BranchIfGreaterThanSigned);

        var chain = Flat(state, [Link(state, 0, continuesWhenTrue), Link(state, 1, continuesWhenTrue: false)], [Code(10), Code(11)]);

        var first = (StructuredIfDraft)chain[0];
        Assert.Equal(continuesWhenTrue ? [0] : [0, 1, 90, 91], chain.Select(Name));
        Assert.Equal(continuesWhenTrue ? [1, 90, 91] : [10, 100 + Join], first.WhenTrue.Regions.Select(Name));
    }

    [Fact]
    public void AChainTooLongToNestStaysFlatBehindTheNegations()
    {
        var count = OrderedChainNestingPolicy.MaximumChainLinks + 1;
        var state = Conditions(count, CilOperation.BranchIfGreaterThanSigned);

        var chain = Flat(state, [.. Enumerable.Range(0, count).Select(index => Link(state, index, true))],
            [.. Enumerable.Range(0, count).Select(index => Code(10 + index))]);

        Assert.Equal(count + 2, chain.Length);
    }

    public static TheoryData<int, bool> Bodies() => new() { { 0, true }, { 1, true }, { 2, true }, { 3, true }, { 4, true }, { 5, false }, { 6, false } };

    // A body that only branches is a br_if, so it stays flat.
    [Theory]
    [MemberData(nameof(Bodies))]
    public void ABodyThatOnlyBranchesStaysFlat(int shape, bool flat)
    {
        StructuredRegionDraft[] regions = shape switch
        {
            0 => [],
            1 => [new StructuredLabelBranchDraft(3)],
            2 => [new StructuredLoopBreakDraft()],
            3 => [new StructuredLoopContinueDraft()],
            4 => [new StructuredDispatcherContinueDraft(3)],
            5 => [Region(10)],
            _ => [Region(10), new StructuredLoopBreakDraft()],
        };
        var state = Conditions(1, CilOperation.BranchIfGreaterThanSigned);

        var chain = Flat(state, [Link(state, 0, true, reachesJoin: false)], [new([.. regions])]);

        Assert.Equal(flat ? 3 : 1, chain.Length);
        Assert.Equal(regions, ((StructuredIfDraft)chain[0]).WhenFalse.Regions);
    }

    private StructuredRegionDraft[] Flat(ControlFlowStructuringState state, ElseIfLink[] links, StructuredSequenceDraft[] bodies)
    {
        var labeled = Assert.IsType<StructuredLabeledBlockDraft>(Assemble(state, flat: true, links, bodies));
        Assert.Equal(Join, labeled.NextBlock);
        return [.. labeled.Body.Regions];
    }

    private StructuredRegionDraft Assemble(ControlFlowStructuringState state, bool flat, ElseIfLink[] links, StructuredSequenceDraft[] bodies) =>
        new ElseIfChainAssembler(new Policy(flat, links.Length), _conditionals, new OrderedComparisonArmFinder(), new OrderedChainNestingPolicy()).Assemble(state, Join, links, bodies, Code(90, 91));

    private static ElseIfLink Link(ControlFlowStructuringState state, int block, bool continuesWhenTrue, bool reachesJoin = true) =>
        new(state.Graph.GetBlock(block), 0, reachesJoin, continuesWhenTrue, 0);

    // One condition after another, comparing doubles or testing an int; block n is the nth condition.
    private static ControlFlowStructuringState Conditions(int count, CilOperation operation)
    {
        var il = new Il();
        for (var index = 0; index < count; index++)
        {
            if (operation == CilOperation.BranchIfGreaterThanSigned)
            {
                il.Emit(CilOperation.LoadFloat64, new CilOperand.ConstantF8(1));
                il.Emit(CilOperation.LoadFloat64, new CilOperand.ConstantF8(2));
            }
            else
            {
                il.Emit(CilOperation.LoadInt32, 1);
            }
            il.Emit(operation, "exit");
        }
        il.Label("exit");
        il.Emit(CilOperation.LoadInt32, 0);
        il.Emit(CilOperation.Return);
        return State(il);
    }

    // Code by a number: a block of that index.
    private static StructuredBlockDraft Region(int index) => new(new BasicBlock(index, index, []));

    private static StructuredSequenceDraft Code(params int[] indexes) => new([.. indexes.Select(Region)]);

    private static int Name(StructuredRegionDraft region) => region switch
    {
        StructuredIfDraft conditional => conditional.ConditionBlock.Index,
        StructuredBlockDraft block => block.Block.Index,
        _ => 100 + ((StructuredLabelBranchDraft)region).TargetBlock,
    };

    private static bool Same(StructuredSequenceDraft expected, StructuredSequenceDraft actual) =>
        expected.Regions.Select(Name).SequenceEqual(actual.Regions.Select(Name));

    private sealed class Policy(bool flat, int links) : IElseIfChainPolicy
    {
        public bool Flattens(int conditions) => conditions == links && flat;
    }
}
