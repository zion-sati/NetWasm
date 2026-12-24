// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static DispatcherFixtures;

// The planner over fakes of its three actors: what it asks of each, and the table it builds of their answers.
public sealed class DispatcherBranchTablePlannerTests
{
    private readonly Orderer _blocks = new();
    private readonly Admission _admission = new();
    private readonly Transitions _transitions = new();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ConstructorRejectsMissingDependency(int missing) =>
        Assert.Throws<ArgumentNullException>(() => new DispatcherBranchTablePlanner(
            missing == 0 ? null! : _blocks,
            missing == 1 ? null! : _admission,
            missing == 2 ? null! : _transitions));

    [Fact]
    public void RejectsAMissingDispatcher() => Assert.Throws<ArgumentNullException>(() => Planner().Plan(null!));

    // The cases are the exits, then the blocks in the order they are given, and admission is asked of exactly those.
    [Fact]
    public void AdmissionIsAskedOfTheExitsThenTheOrderedBlocks()
    {
        var dispatcher = Dispatcher([Block(0, null), Block(1, null)], EmptyExit(5));
        _blocks.Order = new([Block(1, null), Block(0, null)], IsAcyclic: true);
        _admission.Admit = false;

        Assert.Null(Planner().Plan(dispatcher));

        Assert.Same(dispatcher, _admission.AskedDispatcher);
        Assert.Equal([5, 1, 0], _admission.AskedCandidates.Select(candidate => candidate.Target));
        Assert.True(_admission.AskedAcyclic);
        Assert.Empty(_transitions.Asked);
    }

    [Fact]
    public void TheOrdersAcyclicFlagIsPassedToAdmission()
    {
        _blocks.Order = new([Block(0, null)], IsAcyclic: false);
        _admission.Admit = false;

        Planner().Plan(Dispatcher([Block(0, null)]));

        Assert.False(_admission.AskedAcyclic);
    }

    [Fact]
    public void TheBlocksAreOrderedFromTheDispatchersBlocks()
    {
        var blocks = new[] { Block(0, 1), Block(1, null) };
        _blocks.Order = new([.. blocks], IsAcyclic: true);

        Planner().Plan(Dispatcher(blocks));

        Assert.Equal(blocks, _blocks.Asked);
    }

    [Fact]
    public void ATargetTwoCasesShareIsNoTable()
    {
        _blocks.Order = new([Block(0, null)], IsAcyclic: true);

        Assert.Null(Planner().Plan(Dispatcher([Block(0, null)], EmptyExit(0))));
        Assert.Empty(_transitions.Asked);
    }

    // Case i of n answers its target with the depth n - i - 1; every other target of the table is sent past the last case.
    [Fact]
    public void TheTableSendsEachCasesTargetToItsDepthAndAnyOtherPastTheLast()
    {
        var dispatcher = Dispatcher([Block(0, null), Block(4, 0, 2)], EmptyExit(2));
        _blocks.Order = new([Block(4, 0, 2), Block(0, null)], IsAcyclic: true);

        var plan = Planner().Plan(dispatcher)!;

        Assert.Equal([0U, 3U, 2U, 3U, 1U], plan.Targets);
        Assert.Equal([2, 4, 0], plan.Cases.Select(item => item.Target));
        Assert.NotNull(plan.Cases[0].Exit);
        Assert.Null(plan.Cases[0].Block);
        Assert.Null(plan.Cases[1].Exit);
        Assert.Equal(Block(4, 0, 2), plan.Cases[1].Block);
    }

    // Each case's transitions are planned from its own position in the table, an exit's, which has none, as no transition.
    [Fact]
    public void EachCasesTransitionsArePlannedFromItsPosition()
    {
        var dispatcher = Dispatcher([Block(0, null), Block(4, 0, 2)], EmptyExit(2));
        _blocks.Order = new([Block(4, 0, 2), Block(0, null)], IsAcyclic: true);

        var plan = Planner().Plan(dispatcher)!;

        Assert.Equal(
            [(null, 0), (null, 0), (new StructuredBlockId(0), 1), (new StructuredBlockId(2), 1), (null, 2), (null, 2)],
            _transitions.Asked);
        Assert.Equal(new DispatcherTransitionPlan(new StructuredBlockId(0), 1U), plan.Cases[1].WhenTrue);
        Assert.Equal(new DispatcherTransitionPlan(new StructuredBlockId(2), 1U), plan.Cases[1].WhenFalse);
        Assert.Null(plan.Cases[0].WhenTrue);
        Assert.Null(plan.Cases[2].WhenFalse);
    }

    private DispatcherBranchTablePlanner Planner() => new(_blocks, _admission, _transitions);

    private sealed class Orderer : IDispatcherBlockOrderer
    {
        public DispatcherBlockOrder? Order { get; set; }

        public ImmutableArray<StructuredDispatcherBlock> Asked { get; private set; }

        DispatcherBlockOrder IDispatcherBlockOrderer.Order(ImmutableArray<StructuredDispatcherBlock> blocks)
        {
            Asked = blocks;
            return Order ?? new(blocks, IsAcyclic: true);
        }
    }

    private sealed class Admission : IDispatcherTableAdmission
    {
        public bool Admit { get; set; } = true;

        public StructuredDispatcher? AskedDispatcher { get; private set; }

        public ImmutableArray<DispatcherCandidate> AskedCandidates { get; private set; }

        public bool AskedAcyclic { get; private set; }

        public bool Admits(StructuredDispatcher dispatcher, ImmutableArray<DispatcherCandidate> candidates, bool isAcyclic)
        {
            AskedDispatcher = dispatcher;
            AskedCandidates = candidates;
            AskedAcyclic = isAcyclic;
            return Admit;
        }
    }

    private sealed class Transitions : IDispatcherTransitionPlanner
    {
        public List<(StructuredBlockId? Target, int SourceIndex)> Asked { get; } = [];

        public DispatcherTransitionPlan? Plan(
            StructuredBlockId? target,
            int sourceIndex,
            ImmutableArray<DispatcherCandidate> candidates,
            IReadOnlyDictionary<int, int> indices)
        {
            Asked.Add((target, sourceIndex));
            return target is { } successor ? new DispatcherTransitionPlan(successor, (uint)sourceIndex) : null;
        }
    }
}
