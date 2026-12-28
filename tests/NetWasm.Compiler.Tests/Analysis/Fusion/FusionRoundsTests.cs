// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

// Bodies told apart by their stack's size: the method's is 8, each fusion adds one and each replacement of what is left 100.
public sealed class FusionRoundsTests
{
    private const int Budget = 96;
    private const int Trial = 192;
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly ITypedStackValidator Stacks = ValidatedStacks.Create();
    private static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);
    private readonly Rounds _inlining = new();
    private readonly Steps _steps = new();
    private readonly Leftovers _leftovers = new();
    private readonly Leftovers _settled = new();

    private static ManagedMethodBody Given()
    {
        var body = Body(new CilBuilder().Return()) with { MethodInstance = Root, MaxStack = 8 };
        return new(Root, Stacks.Validate(Graphs.Build(body)));
    }

    private FusionRounds Create(int budget = Budget, int trial = Trial, bool isChanged = false) =>
        new(_inlining, _steps, _leftovers, _settled, Graphs, Stacks, budget, trial, isChanged);

    private int Fusions(bool isChanged = false) => Create(isChanged: isChanged).Inline(Given()).MaxStack - 8;

    [Fact]
    public void TheRoundsRunFirstAndTheirBodyIsKeptWithoutAFusion()
    {
        Assert.Equal(0, Fusions());
        Assert.True(_inlining.Ran);
        Assert.Equal([(8, Trial)], _steps.Asked);
    }

    // Each works on the body the one before left.
    [Fact]
    public void FusionsRepeatUntilOneIsDropped()
    {
        _steps.Outcomes = [(true, 50), (true, 150), (false, 50)];

        Assert.Equal(2, Fusions());
        Assert.Equal([(8, Trial), (9, Trial), (10, Trial)], _steps.Asked);
    }

    // The same body is given again, and the fusions after it are held to the budget too.
    [Fact]
    public void AFusionDroppedPastTheBudgetHoldsTheRestToIt()
    {
        _steps.Outcomes = [(true, 150), (false, 97), (true, 90), (true, 90), (false, 0)];

        Assert.Equal(3, Fusions());
        Assert.Equal([(8, Trial), (9, Trial), (9, Budget), (10, Budget), (11, Budget)], _steps.Asked);
    }

    [Fact]
    public void AFusionDroppedWithinTheBudgetIsNotTriedAgain()
    {
        _steps.Outcomes = [(false, Budget)];

        Assert.Equal(0, Fusions());
        Assert.Single(_steps.Asked);
    }

    // What one method's fusions came to says nothing about the next one's.
    [Fact]
    public void EachMethodStartsWithTheTrialBudget()
    {
        _steps.Outcomes = [(false, 97), (false, 0), (false, 0)];
        var rounds = Create();

        rounds.Inline(Given());
        rounds.Inline(Given());

        Assert.Equal([(8, Trial), (8, Budget), (8, Trial)], _steps.Asked);
    }

    [Fact]
    public void TheFusionsAreBounded()
    {
        _steps.Outcomes = [.. Enumerable.Repeat((true, 10), 20)];

        Assert.Equal(FusionRounds.MaximumFusions, Fusions());
    }

    // What a fusion inlined last can leave an object replaceable, whose fields may then hold what the next one is for.
    [Fact]
    public void WhatAFusionLeavesIsReplacedAndTheFusionsGoOn()
    {
        _settled.Left = 1;
        _steps.Outcomes = [(true, 0), (false, 0), (true, 0), (false, 0)];

        Assert.Equal(102, Fusions());
        Assert.Equal([8, 9, 109, 110], _steps.Asked.Select(static asked => asked.MaxStack));
        Assert.Equal([9, 110], _settled.Asked);
        Assert.Empty(_leftovers.Asked);
    }

    // A call opened or a path split before the rounds may have left one, without a fusion.
    [Fact]
    public void WhatAChangedBodyLeavesIsReplacedWithoutAFusion()
    {
        _leftovers.Left = 1;

        Assert.Equal(100, Fusions(isChanged: true));
        Assert.Equal([8, 108], _leftovers.Asked);
        Assert.Empty(_settled.Asked);
    }

    [Fact]
    public void AChangedBodyIsSettledOnceAFusionStays()
    {
        _leftovers.Left = 1;
        _steps.Outcomes = [(false, 0), (true, 0), (false, 0)];

        Assert.Equal(101, Fusions(isChanged: true));
        Assert.Equal([8], _leftovers.Asked);
        Assert.Equal([109], _settled.Asked);
    }

    // Any method that makes an object would pay for the look.
    [Fact]
    public void ABodyNothingChangedIsNotLookedAt()
    {
        _leftovers.Left = 1;

        Assert.Equal(0, Fusions());
        Assert.Empty(_leftovers.Asked);
        Assert.Empty(_settled.Asked);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>("rounds", () => new FusionRounds(null!, _steps, _leftovers, _settled, Graphs, Stacks, Budget, Trial, false));
        Assert.Throws<ArgumentNullException>("step", () => new FusionRounds(_inlining, null!, _leftovers, _settled, Graphs, Stacks, Budget, Trial, false));
        Assert.Throws<ArgumentNullException>("leftovers", () => new FusionRounds(_inlining, _steps, null!, _settled, Graphs, Stacks, Budget, Trial, false));
        Assert.Throws<ArgumentNullException>("settled", () => new FusionRounds(_inlining, _steps, _leftovers, null!, Graphs, Stacks, Budget, Trial, false));
        Assert.Throws<ArgumentNullException>("graphs", () => new FusionRounds(_inlining, _steps, _leftovers, _settled, null!, Stacks, Budget, Trial, false));
        Assert.Throws<ArgumentNullException>("stacks", () => new FusionRounds(_inlining, _steps, _leftovers, _settled, Graphs, null!, Budget, Trial, false));
        Assert.Throws<ArgumentNullException>("method", () => Create().Inline(null!));
    }

    private sealed class Rounds : IInliningRounds
    {
        public bool Ran { get; private set; }

        public CilMethodBody Inline(ManagedMethodBody method)
        {
            Ran = true;
            return method.Body;
        }
    }

    // Replaces as often as there is something left.
    private sealed class Leftovers : IInliningRounds
    {
        public int Left { get; set; }

        public List<int> Asked { get; } = [];

        public CilMethodBody Inline(ManagedMethodBody method)
        {
            Assert.Same(Root, method.Method);
            Asked.Add(method.Body.MaxStack);
            return Left-- > 0 ? method.Body with { MaxStack = method.Body.MaxStack + 100 } : method.Body;
        }
    }

    // Gives the outcomes in turn: whether a fusion stays, and what it brought in.
    private sealed class Steps : IFusionStep
    {
        public List<(bool Stays, int BroughtIn)> Outcomes { get; set; } = [];

        public List<(int MaxStack, int Limit)> Asked { get; } = [];

        public FusionAttempt Fuse(MethodInstanceModel method, CilMethodBody body, int maximumInstructions)
        {
            Assert.Same(Root, method);
            var (stays, broughtIn) = Outcomes.ElementAtOrDefault(Asked.Count);
            Asked.Add((body.MaxStack, maximumInstructions));
            return new(stays ? body with { MaxStack = body.MaxStack + 1 } : null, broughtIn);
        }
    }
}
