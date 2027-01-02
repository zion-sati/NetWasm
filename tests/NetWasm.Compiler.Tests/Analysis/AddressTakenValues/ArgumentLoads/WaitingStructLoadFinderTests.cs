// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.ReturnedArguments;
using Xunit;

using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads.ArgumentLoadsKit;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads;

public sealed class WaitingStructLoadFinderTests
{
    private static readonly MethodInstanceModel TakeLarge = Method(5, ReturnedArgumentsKit.Void, Large, Number);
    private static readonly MethodInstanceModel Maker = Constructor(Method(6, isStatic: false, ReturnedArgumentsKit.Void, Pair, Number));

    [Fact]
    public void AStructThatWaitsForTheNextArgumentGoesToTheCall()
    {
        Assert.Equal([new(0, 3)], Find(new CilBuilder().Load(0).Made().Call(Take).Return()));
        Assert.Equal([new(0, 3)], Find(new CilBuilder().Argument(0).Made().Call(Take).Return()));
        Assert.Equal([new(0, 3)], Find(new CilBuilder().Load(0).Made().Op(CilOperation.NewObject, Calling(Maker)).Op(CilOperation.Pop).Return()));
        Assert.Equal([new(0, 7)], Find(new CilBuilder().Load(0).Chosen().Local(CilOperation.StoreLocal, 2).Load(2).Call(Take).Return()));
    }

    // `Take(pair, a ? b : c)` once Take is inlined: a store into each parameter's local, the last one's first.
    [Fact]
    public void AStructThatWaitsForAStoreGoesToIt()
    {
        Assert.Equal([new(0, 7)], Find(new CilBuilder().Load(0).Chosen().Local(CilOperation.StoreLocal, 2).Local(CilOperation.StoreLocal, 1).Return()));
        Assert.Equal([new(0, 3)], Find(new CilBuilder().Load(0).Call(Make).Local(CilOperation.StoreLocal, 2).Local(CilOperation.StoreArgument, 0).Return()));
        Assert.Empty(Find(new CilBuilder().Load(0).Op(CilOperation.Nop).Local(CilOperation.StoreLocal, 1).Return()));
        Assert.Empty(Find(new CilBuilder().Load(0).Address(0).Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Pair)).Local(CilOperation.StoreLocal, 1).Return()));
    }

    // Ahead of what is pushed right before the call, nops among it, and in the order they had.
    [Fact]
    public void ItGoesAheadOfTheLastPushes()
    {
        Assert.Equal([new(0, 3)], Find(new CilBuilder().Load(0).Load(2).Local(CilOperation.StoreLocal, 2).Op(CilOperation.Nop).Load(1).Op(CilOperation.Nop)
            .Constant(1).Call(TakeTwo).Return()));
        Assert.Equal([new(0, 4), new(1, 4)], Find(new CilBuilder().Load(0).Load(1).Made().Call(TakeTwo).Return()));
    }

    // Two paths meet at the number the call takes last, so the struct goes after it, where it cannot.
    [Fact]
    public void AStructUnderAValueMadeOnTheStackStays()
    {
        Assert.Empty(Find(new CilBuilder().Load(0).Chosen().Call(Take).Return()));
        Assert.Empty(Find(new CilBuilder().Load(0).Call(Make).Call(Take).Return()));
    }

    // Nothing comes between a call and its prefix.
    [Fact]
    public void ItGoesAheadOfAPrefix() =>
        Assert.Equal([new(0, 3)], Find(new CilBuilder().Load(0).Made().Op(CilOperation.Constrained, new CilOperand.TypeIdentity(Number)).Call(Take).Return()));

    // The struct under one that cannot move stays, or it would go above it.
    [Fact]
    public void AStructUnderOneThatStaysStays() =>
        Assert.Empty(Find(new CilBuilder().Load(0).Load(1).Address(1).Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Pair)).Made().Call(TakeTwo).Return()));

    [Fact]
    public void WhatIsNoStructOfFewFieldsStays()
    {
        Assert.Empty(Find(new CilBuilder().Load(3).Made().Call(TakeLarge).Return()));
        Assert.Empty(Find(new CilBuilder().Load(0).Made().Call(Take).Return(), new PairShapes(declaredSize: true)));
        Assert.Empty(Find(new CilBuilder().Address(0).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Pair)).Made().Call(Take).Return()));
        Assert.Empty(Find(new CilBuilder().Constant(1).Call(Make).Op(CilOperation.Add).Op(CilOperation.Pop).Return()));
    }

    // One of two structs, a struct another instruction takes too, and code no path reaches.
    [Fact]
    public void AStructTheCallDoesNotAlwaysTakeStays()
    {
        Assert.Empty(Find(new CilBuilder().Argument(1).Branch(CilOperation.BranchIfTrue, "other").Load(0).Branch(CilOperation.Branch, "end")
            .Label("other").Load(1).Label("end").Made().Call(Take).Return()));
        Assert.Empty(Find(new CilBuilder().Load(0).Op(CilOperation.Duplicate).Op(CilOperation.Pop).Made().Call(Take).Return()));
        Assert.Empty(Find(new CilBuilder().Return().Load(0).Made().Call(Take).Return()));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var (entries, structs, pushes) = (new NonFallthroughEntryFinder(), Movable(), new LastPushFinder());
        Assert.Throws<ArgumentNullException>(() => new WaitingStructLoadFinder(null!, structs, pushes));
        Assert.Throws<ArgumentNullException>(() => new WaitingStructLoadFinder(entries, null!, pushes));
        Assert.Throws<ArgumentNullException>(() => new WaitingStructLoadFinder(entries, structs, null!));
        Assert.Throws<ArgumentNullException>(() => Waiting().Find(null!));
    }

    private static MethodInstanceModel Constructor(MethodInstanceModel method) => method with { Definition = method.Definition with { Name = ".ctor" } };

    private static ImmutableArray<MovedLoad> Find(CilBuilder code, PairShapes? shapes = null) =>
        Waiting(shapes).Find(Read(code));
}
