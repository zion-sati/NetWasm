// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Paths;

using static ObjectReplacementFixtures;
using static JoinedBodies;

public sealed class JoinedAllocationFinderTests
{
    private readonly Constructions _constructions = new();

    private ImmutableArray<JoinedAllocation> Find(CilBuilder code) => new JoinedAllocationFinder(_constructions, new FilledObjectFinder()).Find(Validated(Body(code)));

    private static CilBuilder Made(CilBuilder code) => code.Op(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(1)));

    [Fact]
    public void AnObjectThatFallsIntoTheJoinIsFound() =>
        Assert.Equal([new(4, 5)], Find(Joined().Op(CilOperation.Pop).Return()));

    [Fact]
    public void AnObjectWhosePathBranchesToTheJoinIsFound() =>
        Assert.Equal([new(4, 6)], Find(Made(new CilBuilder().Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "null").Op(CilOperation.Nop))
            .Branch(CilOperation.Branch, "join").Label("null").Op(CilOperation.LoadNull).Label("join").Op(CilOperation.Pop).Return()));

    // The rounds that expose objects store each to a local first.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void AnObjectLoadedFromTheLocalItWentToIsFound(int loaded, bool found) =>
        Assert.Equal(found ? [new(6, 7)] : [], Find(Null().New(0).Load(loaded).Label("join").Op(CilOperation.Pop).Return()));

    // An iterator's method, inlined: its arguments are locals, stored in the object before the paths meet.
    [Fact]
    public void AnObjectFilledOnItsPathIsFound() =>
        Assert.Equal([new(9, 10)], Find(Null().New(0).Load(0).Load(0).Load(1).Access(CilOperation.StoreField, Field(3, "Link", Pair)).Label("join").Op(CilOperation.Pop).Return()));

    [Fact]
    public void ObjectsOfTwoPathsAreNot() =>
        Assert.Empty(Find(Made(Made(new CilBuilder().Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "other"))
            .Branch(CilOperation.Branch, "join").Label("other")).Label("join").Op(CilOperation.Pop).Return()));

    [Fact]
    public void AnObjectThatMeetsNoOtherValueIsNot() =>
        Assert.Empty(Find(Made(new CilBuilder()).Branch(CilOperation.Branch, "next").Label("next").Op(CilOperation.Pop).Return()));

    // The path that only branches brings what was on the stack before it.
    [Fact]
    public void AValueFromBeforeThePathIsNot() =>
        Assert.Empty(Find(Made(new CilBuilder()).Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "other").Branch(CilOperation.Branch, "join")
            .Label("other").Op(CilOperation.Nop).Label("join").Op(CilOperation.Pop).Return()));

    [Fact]
    public void AnObjectNoLocalsCanReplaceIsNot()
    {
        _constructions.Replaceable = false;

        Assert.Empty(Find(Joined().Op(CilOperation.Pop).Return()));
    }

    // Neither a join that never runs, nor a path to one that never does.
    [Fact]
    public void PathsThatNeverRunAreNotRead() =>
        Assert.Empty(Find(Made(new CilBuilder()).Label("join").Op(CilOperation.Pop).Return()
            .Op(CilOperation.LoadNull).Branch(CilOperation.Branch, "join")
            .Op(CilOperation.LoadNull).Label("dead").Op(CilOperation.Pop).Op(CilOperation.LoadNull).Branch(CilOperation.Branch, "dead")));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new JoinedAllocationFinder(null!, new FilledObjectFinder()));
        Assert.Throws<ArgumentNullException>(() => new JoinedAllocationFinder(_constructions, null!));
        Assert.Throws<ArgumentNullException>(() => new JoinedAllocationFinder(_constructions, new FilledObjectFinder()).Find(null!));
    }

    private sealed class Constructions : IReplaceableObjectTypeReader
    {
        public bool Replaceable { get; set; } = true;

        public CliTypeIdentity? Read(CilInstruction instruction) =>
            Replaceable && instruction.Operation == CilOperation.NewObject ? Pair : null;
    }
}
