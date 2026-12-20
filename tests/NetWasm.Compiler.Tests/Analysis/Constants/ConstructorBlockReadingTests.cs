// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

// One block's reading: stores, loads, escapes and rets against the fields followed, with and without the failures the
// walk's last pass marks; locals given the object; a call's arguments and result.
public sealed class ConstructorBlockReadingTests
{
    private static readonly EntityKey OwnerType = new(Assembly, 0x02000001);
    private static readonly EntityKey First = new(Assembly, 0x04000001);
    private static readonly EntityKey Second = new(Assembly, 0x04000002);
    private static readonly EntityKey Unfollowed = new(Assembly, 0x04000003);

    [Fact]
    public void ItCarriesTheOwnerAndTheFieldsFollowed()
    {
        var reading = Reading(failures: null);
        Assert.Equal(OwnerType, reading.Owner);
        Assert.Equal([First, Second], reading.Fields);
    }

    [Fact]
    public void AStoreSetsAFollowedFieldOnly()
    {
        var reading = Reading(failures: null);
        reading.Store(Second);
        reading.Store(Unfollowed);
        Assert.Equal([false, true], reading.Stored);
    }

    // Before the walk's last pass nothing fails; in it, a load of a followed field not set yet fails it.
    [Fact]
    public void ALoadFailsAFieldNotSetYetInTheLastPassOnly()
    {
        Reading(failures: null).Load(First);
        var failures = new bool[2];
        var reading = Reading(failures);
        reading.Store(Second);
        reading.Load(First);
        reading.Load(Second);
        reading.Load(Unfollowed);
        Assert.Equal([true, false], failures);
    }

    [Fact]
    public void AnEscapeFailsEveryFieldNotSetYetAndIsSeenInTheLastPassOnly()
    {
        var first = Reading(failures: null);
        first.Escape();
        Assert.False(first.Escaped);
        var failures = new bool[2];
        var reading = Reading(failures);
        reading.Store(First);
        reading.Escape();
        Assert.True(reading.Escaped);
        Assert.Equal([false, true], failures);
    }

    // A ret fails what an escape fails, and nothing is seen.
    [Fact]
    public void ARetFailsEveryFieldNotSetYet()
    {
        Reading(failures: null).Fail();
        var failures = new bool[2];
        var reading = Reading(failures);
        reading.Store(Second);
        reading.Fail();
        Assert.False(reading.Escaped);
        Assert.Equal([true, false], failures);
    }

    // A local given what may be the object is handed to the walk, which gives it to every handler.
    [Fact]
    public void ALocalGivenWhatMayBeTheObjectIsSpilled()
    {
        var spilled = new List<int>();
        var reading = Reading(failures: null, [ConstructorValue.Other, ConstructorValue.MaybeThis, ConstructorValue.This], spilled);
        reading.StoreLocal(0);
        reading.StoreLocal(1);
        reading.StoreLocal(2);
        Assert.Equal([ConstructorValue.This, ConstructorValue.MaybeThis, ConstructorValue.Other], reading.Locals);
        Assert.Empty(reading.Stack);
        Assert.Equal([0, 1], spilled);
    }

    [Fact]
    public void ACallPassesItsArgumentsAndPushesItsResult()
    {
        // An instance call: its receiver is its first argument.
        var reading = Reading(failures: null, [ConstructorValue.Other, ConstructorValue.This, ConstructorValue.Other]);
        Assert.Equal((ConstructorValue.This, true), reading.Pass(Instruction(CilOperation.Call),
            Method(1, returns: Void, parameters: [Int32], isStatic: false)));
        Assert.Equal([ConstructorValue.Other], reading.Stack);
        // A static call that returns a value, given the object.
        reading = Reading(failures: null, [ConstructorValue.Other, ConstructorValue.MaybeThis]);
        Assert.Equal((ConstructorValue.MaybeThis, true), reading.Pass(Instruction(CilOperation.Call), Method(2, parameters: [Object])));
        Assert.Equal([ConstructorValue.Other, ConstructorValue.Other], reading.Stack);
        // A newobj: its arguments are all that leave, and the new object joins.
        reading = Reading(failures: null, [ConstructorValue.This, ConstructorValue.Other]);
        Assert.Equal((ConstructorValue.Other, false), reading.Pass(Instruction(CilOperation.NewObject),
            Method(3, returns: Void, parameters: [Int32], isStatic: false, name: ".ctor")));
        Assert.Equal([ConstructorValue.This, ConstructorValue.Other], reading.Stack);
        // A call with no arguments has no receiver and leaves the stack alone.
        reading = Reading(failures: null, [ConstructorValue.This]);
        Assert.Equal((ConstructorValue.Other, false), reading.Pass(Instruction(CilOperation.Call), Method(4, returns: Void)));
        Assert.Equal([ConstructorValue.This], reading.Stack);
    }

    private static CilInstruction Instruction(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    private static ConstructorBlockReading Reading(bool[]? failures, ConstructorValue[]? stack = null, List<int>? spilled = null) =>
        new(OwnerType, new Dictionary<EntityKey, int> { [First] = 0, [Second] = 1 }, new bool[2], [.. stack ?? []],
            new ConstructorValue[3], failures, local => spilled?.Add(local));
}
