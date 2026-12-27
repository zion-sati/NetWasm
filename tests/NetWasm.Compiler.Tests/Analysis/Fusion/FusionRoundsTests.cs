// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

// Bodies told apart by their stack's size: the method's is 8, and each fusion adds one.
public sealed class FusionRoundsTests
{
    private const int Budget = 96;
    private const int Trial = 192;
    private static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);
    private readonly Rounds _inlining = new();
    private readonly Steps _steps = new();

    private static ManagedMethodBody Given()
    {
        var body = Body(new CilBuilder().Return()) with { MethodInstance = Root, MaxStack = 8 };
        return new(Root, ValidatedStacks.Create().Validate(new ControlFlowGraphBuilderFactory().Create().Build(body)));
    }

    private int Fusions(int budget = Budget, int trial = Trial) =>
        new FusionRounds(_inlining, _steps, budget, trial).Inline(Given()).MaxStack - 8;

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
        var rounds = new FusionRounds(_inlining, _steps, Budget, Trial);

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

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new FusionRounds(null!, _steps, Budget, Trial));
        Assert.Throws<ArgumentNullException>(() => new FusionRounds(_inlining, null!, Budget, Trial));
        Assert.Throws<ArgumentNullException>(() => new FusionRounds(_inlining, _steps, Budget, Trial).Inline(null!));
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
