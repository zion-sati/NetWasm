// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.ReturnedArguments;

public sealed class OverwrittenVariableAddressFinderTests
{
    private static readonly MethodInstanceModel Two = Method(1, ReturnedArgumentsKit.Void, Ref(Number), Number);
    private static readonly MethodInstanceModel Three = Method(2, ReturnedArgumentsKit.Void, Ref(Number), Ref(Number), Number);
    private static readonly MethodInstanceModel Read = Method(3, Number, Ref(Number));

    [Fact]
    public void AVariableStoredWhileItsAddressWaitsIsOverwritten()
    {
        Assert.Equal([0], Find(new CilBuilder().Address(0).Op(CilOperation.LoadInt32, 5).Local(CilOperation.StoreLocal, 0)
            .Op(CilOperation.LoadInt32, 5).Call(Two).Return()));
        Assert.Equal([0], Find(new CilBuilder().ArgumentAddress(0).Op(CilOperation.LoadInt32, 5).Local(CilOperation.StoreArgument, 0)
            .Op(CilOperation.LoadInt32, 5).Call(Two).Return()));
    }

    // The second load of the address is used at once.
    [Fact]
    public void AVariableWhoseAddressIsTakenAgainWhileItWaitsMayBeOverwritten() =>
        Assert.Equal([0], Find(new CilBuilder().Address(0).Address(0).Call(Read).Call(Two).Return()));

    // Each address that waits at the store, and not the other variable's.
    [Fact]
    public void EveryAddressThatWaitsCounts() =>
        Assert.Equal([0, 2], Find(new CilBuilder().Address(0).Address(1).Address(0).Op(CilOperation.LoadInt32, 5).Local(CilOperation.StoreLocal, 0)
            .Op(CilOperation.LoadInt32, 5).Call(Three).Op(CilOperation.Pop).Return()));

    // Read while the address waits, written before its load and after its use, and another variable of the same number.
    [Fact]
    public void AnyOtherAccessLeavesTheAddress() =>
        Assert.Empty(Find(new CilBuilder().Op(CilOperation.LoadInt32, 5).Local(CilOperation.StoreLocal, 0)
            .Address(0).Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 1)
            .Op(CilOperation.LoadInt32, 5).Local(CilOperation.StoreArgument, 0).Local(CilOperation.LoadLocal, 1).Call(Two)
            .Op(CilOperation.LoadInt32, 5).Local(CilOperation.StoreLocal, 0).Return()));

    // Where paths bring different values, the stack names no instruction.
    [Fact]
    public void AValueOfNoKnownProducerIsNoAddress()
    {
        var body = Addressed(Body([Number], [Number], new CilBuilder().Address(0).Op(CilOperation.LoadInt32, 5).Local(CilOperation.StoreLocal, 0)
            .Op(CilOperation.LoadInt32, 5).Call(Two).Return()));
        var unknown = body.Origins.Producers.Select(static stack => stack.Select(static _ => -1).ToImmutableArray()).ToImmutableArray();

        Assert.Empty(new OverwrittenVariableAddressFinder(new SlotAccessReader()).Find(body with { Origins = body.Origins with { Producers = unknown } }));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new OverwrittenVariableAddressFinder(null!));
        Assert.Throws<ArgumentNullException>(() => new OverwrittenVariableAddressFinder(new SlotAccessReader()).Find(null!));
    }

    private static int[] Find(CilBuilder code) =>
        [.. new OverwrittenVariableAddressFinder(new SlotAccessReader()).Find(Addressed(Body([Number], [Number, Number], code))).Order()];
}
