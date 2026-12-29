// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading;

public sealed class StateLocalFinderTests
{
    private static ImmutableArray<ImmutableArray<int>> Find(CilMethodBody body) =>
        new StateLocalFinder(new SlotAccessReader(), new HandledLocalFinder(new HandlerCodeReader()), new CountingStoreFinder(), Copies).Find(body);

    private static CopySourceReader Copies => new(new SlotAccessReader());

    private static IntegerCode Read(IntegerCode code, params int[] locals)
    {
        foreach (var local in locals) code.Load(local).Op(CilOperation.Pop);
        return code.Ld(0).Op(CilOperation.Return);
    }

    [Fact]
    public void ALocalSetToConstantsOnlyIsAState()
    {
        // 0 is a state; 1 is set to a constant and to an argument, 2 to a constant nothing reads.
        var body = Read(new IntegerCode().Ld(1).Store(0).Ld(2).Store(0).Ld(4).Store(1).Arg(0).Store(1).Ld(3).Store(2), 0, 1).Zeroed();

        Assert.Equal([0], Assert.Single(Find(body)));
    }

    [Fact]
    public void CopiesOfAStateBelongToIt()
    {
        // 1 and 2 copy 0, 4 is a state of its own, and 3 is only set to itself.
        var body = Read(new IntegerCode().Ld(1).Store(0).Load(0).Store(1).Load(1).Store(2).Load(3).Store(3).Ld(5).Store(4), 0, 1, 2, 3, 4)
            .Zeroed(locals: 5);

        var groups = Find(body);

        Assert.Equal(2, groups.Length);
        Assert.Equal([0, 1, 2], groups[0]);
        Assert.Equal([4], groups[1]);
    }

    [Fact]
    public void ALocalAnotherIsCopiedToIsNoStateNorAreItsCopies()
    {
        // 0 is set to an argument, copied to 1, and that to 2; both are set to constants too.
        var body = Read(new IntegerCode().Arg(0).Store(0).Load(0).Store(1).Load(1).Store(2).Load(0).Store(2).Ld(1).Store(1).Ld(1).Store(2), 0, 1, 2)
            .Zeroed();

        Assert.Empty(Find(body));
    }

    // 0 counts on from a constant; 1 counts by an argument, 2 on from 0, and 3 counts and is set to an argument.
    [Fact]
    public void ALocalThatCountsOnFromAConstantIsAState()
    {
        IntegerCode Count(IntegerCode code, int from, int to) => code.Load(from).Ld(1).Op(CilOperation.Add).Store(to);
        var code = new IntegerCode().Ld(4).Store(0).Ld(4).Store(1).Ld(4).Store(2).Ld(4).Store(3).Arg(0).Store(3);
        code = Count(Count(Count(code, 0, 0), 0, 2), 3, 3).Load(1).Arg(0).Op(CilOperation.Add).Store(1);

        Assert.Equal([0], Assert.Single(Find(Read(code, 0, 1, 2, 3).Zeroed(locals: 4))));
    }

    private static StateLocalFinder Moved() => new(new SlotAccessReader(), new NoHandledLocals(), new CountingStoreFinder(), new MovedSourceReader(Copies));

    // Local 1 is worked out from the count in local 0, and local 2 from an argument.
    [Fact]
    public void ALocalWorkedOutFromACountIsOfItsState()
    {
        var code = new IntegerCode().Ld(4).Store(0).Load(0).Ld(1).Op(CilOperation.Add).Store(0)
            .Load(0).Ld(-1).Op(CilOperation.Add).Ld(1).Op(CilOperation.Subtract).Store(1).Arg(0).Ld(1).Op(CilOperation.Add).Store(2).Load(1).Ld(2).Op(CilOperation.Multiply).Store(3);
        var body = Read(code, 0, 1, 2, 3).Zeroed(locals: 4);

        Assert.Equal([0, 1], Assert.Single(Moved().Find(body)));
        Assert.Empty(Find(body).Where(static state => state.Contains(1)));
    }

    // Local 1 is a state that does not count.
    [Fact]
    public void OnlyStatesThatCountAreCounted()
    {
        var plain = Read(new IntegerCode().Ld(1).Store(1), 1).Zeroed();
        var both = Read(new IntegerCode().Ld(1).Store(1).Ld(4).Store(0).Load(0).Ld(1).Op(CilOperation.Add).Store(0), 0, 1).Zeroed();
        var counted = new CountedStateLocalFinder(Moved(), new CountingStoreFinder());

        Assert.Empty(counted.Find(plain));
        Assert.Equal(2, Moved().Find(both).Length);
        Assert.Equal([0], Assert.Single(counted.Find(both)));
    }

    [Fact]
    public void ALocalSeenWithoutALoadOrAStoreIsNoState()
    {
        var body = Read(new IntegerCode().Ld(1).Store(0).Ld(1).Store(1).Ld(1).Store(2), 0, 1, 2).Zeroed();
        var address = Read(new IntegerCode().Ld(1).Store(0).Op(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop), 0).Zeroed();

        Assert.Equal(3, Find(body).Length);
        Assert.Equal([[0], [2]], Find(body with { PinnedLocals = [1] }).Select(static group => group.ToArray()));
        Assert.Empty(Find(address));
    }

    [Theory]
    [InlineData(CliValueKind.I8)]
    [InlineData(CliValueKind.ManagedReference)]
    public void ALocalOfAnotherTypeIsNoState(CliValueKind kind) =>
        Assert.Empty(Find(Read(new IntegerCode().Ld(1).Store(0), 0).Body([kind])));

    // 0 is used in a filter, 1 in the nested finally of a handler, 2 in the handler after that finally, 3 outside only.
    [Fact]
    public void ALocalAHandlerOrAFilterUsesIsNoState()
    {
        var code = new IntegerCode();
        for (var local = 0; local < 4; local++) code.Ld(1).Store(local).Load(local).Op(CilOperation.Pop);
        var body = code
            .Label("try").Go(CilOperation.Leave, "end")
            .Label("filter").Op(CilOperation.Pop).Load(0).Op(CilOperation.EndFilter)
            .Label("handler").Op(CilOperation.Pop)
            .Label("inner").Go(CilOperation.Leave, "after")
            .Label("finally").Load(1).Op(CilOperation.Pop).Op(CilOperation.EndFinally)
            .Label("after").Ld(2).Store(2).Go(CilOperation.Leave, "end")
            .Label("end").Load(3).Op(CilOperation.Return)
            .Body([.. Enumerable.Repeat(CliValueKind.I4, 4)], labels =>
            [
                new(CilExceptionRegionKind.Finally, labels["inner"], 1, labels["finally"], 3, null, null),
                new(CilExceptionRegionKind.Filter, labels["try"], 1, labels["handler"], labels["end"] - labels["handler"], null, labels["filter"]),
            ]);

        Assert.Equal([3], Assert.Single(Find(body)));
        Assert.Empty(Find(body with
        {
            ExceptionRegions = [body.ExceptionRegions[0], body.ExceptionRegions[1] with { PassThroughLocal = 3 }],
        }));
    }

    // to = from + 1
    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(0, 0, null)]
    public void ALocalMovedOnFromItselfHasNoOtherSource(int from, int to, int? source) =>
        Assert.Equal(source, new MovedSourceReader(Copies).Read(
            new IntegerCode().Ld(0).Store(0).Load(from).Ld(1).Op(CilOperation.Add).Store(to).Op(CilOperation.Return).Body([CliValueKind.I4, CliValueKind.I4]).Instructions, 5));

    [Fact]
    public void NothingIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new StateLocalFinder(null!, new NoHandledLocals(), new CountingStoreFinder(), Copies));
        Assert.Throws<ArgumentNullException>(() => new StateLocalFinder(new SlotAccessReader(), null!, new CountingStoreFinder(), Copies));
        Assert.Throws<ArgumentNullException>(() => new StateLocalFinder(new SlotAccessReader(), new NoHandledLocals(), null!, Copies));
        Assert.Throws<ArgumentNullException>(() => new StateLocalFinder(new SlotAccessReader(), new NoHandledLocals(), new CountingStoreFinder(), null!));
        Assert.Throws<ArgumentNullException>(() => new CopySourceReader(null!));
        Assert.Throws<ArgumentNullException>(() => new MovedSourceReader(null!));
        Assert.Throws<ArgumentNullException>(() => new CountedStateLocalFinder(null!, new CountingStoreFinder()));
        Assert.Throws<ArgumentNullException>(() => new CountedStateLocalFinder(Moved(), null!));
        Assert.Throws<ArgumentNullException>(() => new CountedStateLocalFinder(Moved(), new CountingStoreFinder()).Find(null!));
        Assert.Throws<ArgumentNullException>(() => Find(null!));
    }
}
