// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms.ArrayIdiomFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms;

public sealed class ArrayLoopIdiomMatcherTests
{
    private readonly FakeBounds _bounds = new(TenTest());
    private readonly FakeSteps _steps = new() { Result = 0 };
    private readonly FakeFills _fills = new(new IdiomCall([], [], 0));
    private readonly FakeCopies _copies = new(new IdiomCall([], [], 1));

    private IdiomCall? Match(ImmutableArray<CilInstruction> instructions, int jump = FillJump) =>
        new ArrayLoopIdiomMatcher(_bounds, _steps, _fills, _copies).Match(Body(instructions), jump, FillCondition, Facts((1, 16)));

    [Fact]
    public void GivesTheFillOfAStoreItsCounterAndTest()
    {
        var instructions = FillLoop();

        var call = Match(instructions);

        Assert.Same(_fills.Result, call);
        var site = Assert.Single(_fills.Sites);
        Assert.Equal((FillJump, FillStore, 0, I4), (site.Jump, site.Store, site.Counter, site.Element));
        Assert.Same(_bounds.Result, site.Test);
        Assert.Equal(16, site.Facts.Lengths[1]);
        Assert.Empty(_copies.Sites);
        Assert.Equal((FillCondition + 1, 0), Assert.Single(_bounds.Read));
        var (first, locals) = Assert.Single(_steps.Asked);
        Assert.Equal(FillCondition - 4, first);
        Assert.Equal(I4, locals[0]);
    }

    [Fact]
    public void AsksForACopyWhereNoFillMatches()
    {
        _fills.Result = null;

        Assert.Same(_copies.Result, Match(FillLoop()));
    }

    [Fact]
    public void DeclinesATestThatDoesNotStartWithALoad()
    {
        var instructions = FillLoop().SetItem(FillCondition, Constant(0, FillCondition));

        Assert.Null(Match(instructions));
        Assert.Empty(_bounds.Read);
    }

    [Fact]
    public void DeclinesATestWithNoBound()
    {
        _bounds.Result = null;

        Assert.Null(Match(FillLoop()));
        Assert.Empty(_steps.Asked);
    }

    [Fact]
    public void DeclinesATestWhoseBranchHasNoTarget()
    {
        _bounds.Result = TenTest(FillStore);

        Assert.Null(Match(FillLoop()));
    }

    [Fact]
    public void DeclinesABranchBackToElsewhere()
    {
        var instructions = FillLoop();
        instructions = instructions.SetItem(
            FillBranch, instructions[FillBranch] with { Operand = new CilOperand.BranchTarget(FillStore) });

        Assert.Null(Match(instructions));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    public void DeclinesABodyThatDoesNotEndWithTheCountersStep(int? stepped)
    {
        _steps.Result = stepped;

        Assert.Null(Match(FillLoop()));
        Assert.Empty(_fills.Sites);
    }

    [Fact]
    public void DeclinesALoopWithNoRoomForAStep()
    {
        // The jump is where the step would start, and the branch goes back to what follows it.
        var instructions = FillLoop();
        instructions = instructions.SetItem(FillBranch, instructions[FillBranch] with { Operand = new CilOperand.BranchTarget(FillCondition - 3) });

        Assert.Null(Match(instructions, FillCondition - 4));
        Assert.Empty(_steps.Asked);
    }

    [Fact]
    public void DeclinesABodyThatDoesNotEndWithAStore()
    {
        var instructions = FillLoop().SetItem(FillStore, At(FillStore, CilOperation.Pop));

        Assert.Null(Match(instructions));
        Assert.Empty(_fills.Sites);
    }

    [Fact]
    public void DeclinesAReferenceElement()
    {
        var instructions = FillLoop();
        instructions = instructions.SetItem(
            FillStore, instructions[FillStore] with { Operand = new CilOperand.TypeIdentity(Reference) });

        Assert.Null(Match(instructions));
        Assert.Empty(_fills.Sites);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopIdiomMatcher(null!, _steps, _fills, _copies));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopIdiomMatcher(_bounds, null!, _fills, _copies));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopIdiomMatcher(_bounds, _steps, null!, _copies));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopIdiomMatcher(_bounds, _steps, _fills, null!));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopIdiomMatcher(_bounds, _steps, _fills, _copies).Match(null!, 0, 0, Facts()));
    }

    private sealed class FakeBounds(LoopTest? test) : ILoopBoundReader
    {
        public LoopTest? Result { get; set; } = test;

        public List<(int Bound, int Counter)> Read { get; } = [];

        LoopTest? ILoopBoundReader.Read(ImmutableArray<CilInstruction> instructions, int bound, int counter)
        {
            Read.Add((bound, counter));
            return Result;
        }
    }

    private sealed class FakeSteps : IIntCounterStepReader
    {
        public int? Result { get; set; }

        public List<(int First, ImmutableArray<CliTypeIdentity> Locals)> Asked { get; } = [];

        public int? Read(ReadOnlySpan<CilInstruction> code, ImmutableArray<CliTypeIdentity> locals)
        {
            Asked.Add((code[0].Offset, locals));
            return Result;
        }
    }

    private sealed class FakeFills(IdiomCall? call) : IFillIdiomMatcher
    {
        public IdiomCall? Result { get; set; } = call;

        public List<IdiomSite> Sites { get; } = [];

        public IdiomCall? Match(IdiomSite site)
        {
            Sites.Add(site);
            return Result;
        }
    }

    private sealed class FakeCopies(IdiomCall? call) : ICopyIdiomMatcher
    {
        public IdiomCall? Result { get; } = call;

        public List<IdiomSite> Sites { get; } = [];

        public IdiomCall? Match(IdiomSite site)
        {
            Sites.Add(site);
            return Result;
        }
    }
}
