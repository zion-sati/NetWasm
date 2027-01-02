// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class MetObjectFinderTests
{
    private readonly Locals _locals = new() { Held = { [0] = Pair, [1] = Pair, [2] = Other } };

    private string Find(CilBuilder code) => string.Join(" ", new MetObjectFinder(new NonFallthroughEntryFinder(), _locals)
        .Find(Body(code.Op(CilOperation.Pop).Return())).Select(static met => $"{met.Join}:{string.Join(",", met.Loads)}" + (met.Type == Pair ? "" : "!")));

    // Two paths: the first ends as given and branches to the join, the second runs into it.
    private static CilBuilder Paths(Func<CilBuilder, CilBuilder> one, Func<CilBuilder, CilBuilder> two) =>
        two(one(new CilBuilder().Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "two")).Branch(CilOperation.Branch, "join").Label("two")).Label("join");

    [Fact]
    public void TheLoadsOfEveryPathAreFound()
    {
        Assert.Equal("5:2,4", Find(Paths(static code => code.Load(0), static code => code.Load(1))));
        Assert.Equal("5:2,4!", Find(Paths(static code => code.Load(2), static code => code.Load(2))));
        // Nops after a load are passed.
        Assert.Equal("7:2,5", Find(Paths(static code => code.Load(0).Op(CilOperation.Nop), static code => code.Load(1).Op(CilOperation.Nop))));
    }

    // Both paths branch, and what is written right before the join never runs into it.
    [Fact]
    public void AJoinNothingRunsIntoIsFound()
    {
        Assert.Equal("7:2,4", Find(Paths(static code => code.Load(0), static code => code.Load(1).Branch(CilOperation.Branch, "join").Return())));
    }

    [Fact]
    public void APathThatBringsAnythingElseRefusesTheJoin()
    {
        Assert.Equal("", Find(Paths(static code => code.Load(0), static code => code.Op(CilOperation.LoadNull))));
        Assert.Equal("", Find(Paths(static code => code.Op(CilOperation.LoadNull), static code => code.Load(0))));
        Assert.Equal("", Find(Paths(static code => code.Load(0), static code => code.Load(2))));
        _locals.Held.Remove(1);
        Assert.Equal("", Find(Paths(static code => code.Load(0), static code => code.Load(1))));
    }

    [Fact]
    public void AJoinReachedByAnotherBranchIsNotFound() =>
        Assert.Equal("", Find(new CilBuilder().Load(0).Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "join").Op(CilOperation.Pop).Load(1).Label("join")));

    // The local loaded right before a conditional branch is its condition, and what it brings was loaded earlier.
    [Fact]
    public void AConditionIsNotWhatItsBranchBrings() =>
        Assert.Equal("", Find(new CilBuilder().Load(0).Load(1).Branch(CilOperation.BranchIfTrue, "join").Op(CilOperation.Pop)
            .Load(0).Branch(CilOperation.Branch, "join").Return().Label("join")));

    [Fact]
    public void APathWithNothingBeforeItsBranchRefusesTheJoin() =>
        Assert.Equal("", Find(new CilBuilder().Op(CilOperation.Nop).Branch(CilOperation.Branch, "join")
            .Load(0).Branch(CilOperation.Branch, "join").Load(1).Label("join")));

    [Fact]
    public void OnePathAloneIsNoJoin() =>
        Assert.Equal("", Find(new CilBuilder().Load(0).Branch(CilOperation.Branch, "join").Return().Label("join")));

    // A path that comes in after the load brings a value of its own.
    [Theory]
    [InlineData("branch", "")]
    [InlineData("nop", "")]
    [InlineData("into", "")]
    [InlineData("none", "10:6,8")]
    public void APathThatComesInAfterTheLoadRefusesTheJoin(string label, string found) =>
        Assert.Equal(found, Find(new CilBuilder().Op(CilOperation.LoadNull).Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, label == "none" ? "drop" : label)
            .Label("drop").Op(CilOperation.Pop).Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "two")
            .Load(0).Label("branch").Branch(CilOperation.Branch, "join").Label("two").Load(1).Label("nop").Op(CilOperation.Nop).Label("into").Label("join")));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new MetObjectFinder(null!, _locals));
        Assert.Throws<ArgumentNullException>(() => new MetObjectFinder(new NonFallthroughEntryFinder(), null!));
        Assert.Throws<ArgumentNullException>(() => new MetObjectFinder(new NonFallthroughEntryFinder(), _locals).Find(null!));
    }

    private sealed class Locals : INewObjectLocalFinder
    {
        public Dictionary<int, CliTypeIdentity> Held { get; } = [];

        public IReadOnlyDictionary<int, CliTypeIdentity> Find(CilMethodBody body) => Held;
    }
}
