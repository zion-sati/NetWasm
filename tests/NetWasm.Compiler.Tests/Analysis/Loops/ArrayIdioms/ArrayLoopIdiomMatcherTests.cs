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
    private readonly FakeIncrements _increments = new(true);
    private readonly FakeFills _fills = new(new IdiomCall([], [], 0));
    private readonly FakeCopies _copies = new(new IdiomCall([], [], 1));

    private IdiomCall? Match(ImmutableArray<CilInstruction> instructions) =>
        new ArrayLoopIdiomMatcher(_bounds, _increments, _fills, _copies).Match(instructions, FillJump, FillCondition, Facts((1, 16)));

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
        Assert.Equal((FillJump, FillCondition, 0), Assert.Single(_increments.Checked));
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
        Assert.Empty(_increments.Checked);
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

    [Fact]
    public void DeclinesABodyThatDoesNotEndWithTheIncrement()
    {
        _increments.Result = false;

        Assert.Null(Match(FillLoop()));
        Assert.Empty(_fills.Sites);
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
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopIdiomMatcher(null!, _increments, _fills, _copies));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopIdiomMatcher(_bounds, null!, _fills, _copies));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopIdiomMatcher(_bounds, _increments, null!, _copies));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopIdiomMatcher(_bounds, _increments, _fills, null!));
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

    private sealed class FakeIncrements(bool result) : ICounterIncrementChecker
    {
        public bool Result { get; set; } = result;

        public List<(int Jump, int Condition, int Counter)> Checked { get; } = [];

        public bool Check(ImmutableArray<CilInstruction> instructions, int jump, int condition, int counter)
        {
            Checked.Add((jump, condition, counter));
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
