// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms.ArrayIdiomFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms;

public sealed class FillIdiomMatcherTests
{
    private readonly FakeArrayMethods _methods = new();

    private static IdiomSite Site(ImmutableArray<CilInstruction> instructions, int store = FillStore, CliTypeIdentity? element = null) =>
        new(instructions, FillJump, store, 0, element ?? I4, TenTest(), Facts());

    [Theory]
    [InlineData(true, "FillInBounds")]
    [InlineData(false, "Fill")]
    public void CallsTheHelperThatFillsFromTheCounter(bool proved, string helper)
    {
        var starts = new FakeStarts(0);
        var prover = new FakeProver(proved);

        var call = new FillIdiomMatcher(_methods, starts, prover).Match(Site(FillLoop()))!;

        Assert.Equal((helper, I4), Assert.Single(_methods.Resolved));
        Assert.Equal(
            [
                (CilOperation.LoadLocal, new CilOperand.Index(1)), (CilOperation.LoadLocal, new CilOperand.Index(0)),
                Shape(Constant(10)), Shape(Constant(7)),
                (CilOperation.Call, call.Instructions[4].Operand), (CilOperation.StoreLocal, new CilOperand.Index(0)),
            ],
            Shapes(call.Instructions));
        Assert.Equal(FillBranch, call.Branch);
        Assert.Equal(Shape(Constant(10)), Shape(Assert.Single(call.End)));
        Assert.Equal((FillJump, 0), Assert.Single(starts.Read));
        var asked = Assert.Single(prover.Proved);
        Assert.Equal(0, asked.Start);
        Assert.Equal(new CilOperand.Index(1), Assert.Single(asked.Arrays).Operand);
    }

    [Fact]
    public void DeclinesABodyThatIsNotOneStoreOfAValue() => Assert.Null(Match(Site(CopyLoop(), CopyStore)));

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void DeclinesAnythingElseStored(int wrong)
    {
        var instructions = FillLoop();
        instructions = instructions.SetItem(wrong, instructions[wrong] with { Operation = CilOperation.Nop });

        Assert.Null(Match(Site(instructions)));
    }

    private IdiomCall? Match(IdiomSite site) =>
        new FillIdiomMatcher(_methods, new FakeStarts(0), new FakeProver(true)).Match(site);

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new FillIdiomMatcher(null!, new FakeStarts(0), new FakeProver(true)));
        Assert.Throws<ArgumentNullException>(() => new FillIdiomMatcher(_methods, null!, new FakeProver(true)));
        Assert.Throws<ArgumentNullException>(() => new FillIdiomMatcher(_methods, new FakeStarts(0), null!));
    }
}
