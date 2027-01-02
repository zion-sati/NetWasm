// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Fusion;

using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads.ArgumentLoadsKit;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads;

public sealed class LastPushFinderTests
{
    [Fact]
    public void ThePushesOfTheArgumentsCount()
    {
        Assert.Equal((0, 2), Find(new CilBuilder().Load(0).Constant(1).Call(Take).Return(), 2, 2));
        // The value under the arguments is not one of them.
        Assert.Equal((1, 2), Find(new CilBuilder().Constant(5).Load(0).Constant(1).Call(Take).Op(CilOperation.Pop).Return(), 3, 2));
        Assert.Equal((0, 1), Find(new CilBuilder().Load(2).Op(CilOperation.Nop).Op(CilOperation.Constrained, new CilOperand.TypeIdentity(Number)).Call(Take).Return(), 3, 1));
    }

    [Fact]
    public void WhatIsComputedEndsThem() =>
        Assert.Equal((2, 1), Find(new CilBuilder().Load(0).Call(Make).Constant(1).Call(TakeTwo).Return(), 3, 3));

    // Another path comes to the call with its own last argument.
    [Fact]
    public void ABranchTargetEndsThem() =>
        Assert.Equal((6, 0), Find(new CilBuilder().Load(0).Chosen().Call(Take).Return(), 6, 2));

    [Fact]
    public void TheEntriesAreRequired() =>
        Assert.Throws<ArgumentNullException>(() => new LastPushFinder().Find([], null!, 0, 0));

    private static (int Start, int Pushed) Find(CilBuilder code, int call, int arguments)
    {
        var body = Passing(code);
        return new LastPushFinder().Find(body.Instructions, new NonFallthroughEntryFinder().Find(body), call, arguments);
    }
}
