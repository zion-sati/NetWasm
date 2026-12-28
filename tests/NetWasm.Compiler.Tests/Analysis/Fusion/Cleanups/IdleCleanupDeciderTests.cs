// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion.Cleanups;
using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Cleanups;

using static CleanupFixtures;
using static ObjectReplacementFixtures;

public sealed class IdleCleanupDeciderTests
{
    private static IdleCleanupDecider Decider(CilMethodBody? body = null) => new(
        body is null ? new NamedBodies() : new NamedBodies((Dispose, body)), new InstanceFieldReader(),
        new StateOperationEvaluator(new IntegerComparisonOperationDecider()));

    private static bool IsIdle(CilBuilder code, int state, params CilExceptionRegion[] regions) =>
        Decider(Body(code, regions)).IsIdle(Dispose, Pair, new(First.Definition.Key, state));

    // if (state == -3 || state == 1) Finally(); state = -2;
    private static CilBuilder Compiled() => new CilBuilder().LoadState().Local(CilOperation.StoreLocal, 0)
        .Load(0).Number(-3).Branch(CilOperation.BranchIfEqual, "clean").Load(0).Number(1).Branch(CilOperation.BranchIfNotEqual, "done")
        .Label("clean").This().Call(Finally)
        .Label("done").StoreState(-2).Return();

    [Theory]
    [InlineData(-2, true)]
    [InlineData(-1, true)]
    [InlineData(-3, false)]
    [InlineData(1, false)]
    public void TheNumberDecidesWhichWayTheCleanupGoes(int state, bool expected) => Assert.Equal(expected, IsIdle(Compiled(), state));

    // The tests after a store see what was stored.
    [Fact]
    public void AStoreToTheStateIsSeen()
    {
        static CilBuilder Code(int stored) => new CilBuilder().StoreState(stored).LoadState().Branch(CilOperation.BranchIfFalse, "done")
            .Call(Seen).Label("done").Return();
        Assert.True(IsIdle(Code(0), 7));
        Assert.False(IsIdle(Code(1), 0));
    }

    [Theory]
    [InlineData(CilOperation.BranchIfTrue, 5, true)]
    [InlineData(CilOperation.BranchIfTrue, 0, false)]
    [InlineData(CilOperation.BranchIfFalse, 0, true)]
    [InlineData(CilOperation.BranchIfFalse, 5, false)]
    public void ATestOfTheNumberItselfGoesByIt(CilOperation operation, int state, bool expected) => Assert.Equal(expected, IsIdle(
        new CilBuilder().LoadState().Branch(operation, "done").Call(Seen).Label("done").Return(), state));

    [Theory]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void AComputedNumberIsFollowed(int state, bool expected) => Assert.Equal(expected, IsIdle(
        new CilBuilder().LoadState().Number(4).Op(CilOperation.CompareEqual).Branch(CilOperation.BranchIfTrue, "done").Call(Seen).Label("done").Return(), state));

    // The object's other fields are cleared, whichever way C# writes it, and nobody sees it.
    [Fact]
    public void StoresToTheObjectsOwnFieldsAreIdle() => Assert.True(IsIdle(new CilBuilder().Op(CilOperation.Nop)
        .This().Op(CilOperation.LoadNull).Access(CilOperation.StoreField, Second)
        .This().Access(CilOperation.LoadFieldAddress, Second).Op(CilOperation.InitializeObject)
        .Branch(CilOperation.Branch, "end").Call(Seen).Label("end").Return(), 0));

    [Fact]
    public void AnythingThatCanBeSeenOrIsUnknownIsNotIdle()
    {
        Assert.False(IsIdle(new CilBuilder().Call(Seen).Return(), 0));
        // A field of something else than the object, which can be null too.
        Assert.False(IsIdle(new CilBuilder().Load(0).Access(CilOperation.LoadField, First).Op(CilOperation.Pop).Return(), 0));
        Assert.False(IsIdle(new CilBuilder().Load(0).Number(1).Access(CilOperation.StoreField, First).Return(), 0));
        Assert.False(IsIdle(new CilBuilder().Load(0).Access(CilOperation.LoadFieldAddress, Second).Op(CilOperation.InitializeObject).Return(), 0));
        // The state's own address.
        Assert.False(IsIdle(new CilBuilder().This().Access(CilOperation.LoadFieldAddress, First).Op(CilOperation.InitializeObject).Return(), 0));
        Assert.False(IsIdle(new CilBuilder().Load(0).Op(CilOperation.InitializeObject).Return(), 0));
        // A value the number does not give.
        Assert.False(IsIdle(new CilBuilder().This().Access(CilOperation.LoadField, Second).Branch(CilOperation.BranchIfTrue, "end").Label("end").Return(), 0));
        Assert.False(IsIdle(new CilBuilder().Load(0).Number(1).Op(CilOperation.Add).Return(), 0));
        Assert.False(IsIdle(new CilBuilder().Number(1).Load(0).Op(CilOperation.Add).Return(), 0));
        Assert.False(IsIdle(new CilBuilder().Number(1).Number(0).Op(CilOperation.Divide).Return(), 0));
    }

    [Fact]
    public void ALoopIsNotIdle() => Assert.False(IsIdle(new CilBuilder().Label("again").Branch(CilOperation.Branch, "again").Return(), 0));

    [Theory]
    [InlineData(CilExceptionRegionKind.Fault, 0, true)]
    [InlineData(CilExceptionRegionKind.Finally, 0, false)]
    [InlineData(CilExceptionRegionKind.Finally, 2, true)]
    public void ALeaveThatRunsAFinallyIsNotIdle(CilExceptionRegionKind kind, int start, bool expected) => Assert.Equal(expected, IsIdle(
        new CilBuilder().Op(CilOperation.Nop).Branch(CilOperation.Leave, "end").Op(CilOperation.EndFinally).Label("end").Return(), 0,
        Region(kind, start, 2 - Math.Min(start, 1), 2, 1)));

    [Fact]
    public void AMethodWithoutABodyIsNotIdle() => Assert.False(Decider().IsIdle(Dispose, Pair, new(First.Definition.Key, 0)));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var (bodies, fields, operations) = (new NamedBodies(), new InstanceFieldReader(), new StateOperationEvaluator(new IntegerComparisonOperationDecider()));
        Assert.Throws<ArgumentNullException>(() => new IdleCleanupDecider(null!, fields, operations));
        Assert.Throws<ArgumentNullException>(() => new IdleCleanupDecider(bodies, null!, operations));
        Assert.Throws<ArgumentNullException>(() => new IdleCleanupDecider(bodies, fields, null!));
        Assert.Throws<ArgumentNullException>(() => Decider().IsIdle(null!, Pair, default));
        Assert.Throws<ArgumentNullException>(() => Decider().IsIdle(Dispose, null!, default));
    }
}
