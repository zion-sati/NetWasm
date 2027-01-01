// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Fusion;
using NetWasm.Compiler.Tests.Analysis.ReturnedArguments;

using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads.ArgumentLoadsKit;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads;

public sealed class ComputedArgumentKeeperTests
{
    private static readonly MethodInstanceModel TakeNumbers = Method(7, ReturnedArgumentsKit.Void, Pair, Number, Number);
    private static readonly MethodInstanceModel PairOf = Method(8, Pair);
    private static readonly MethodInstanceModel TakeInto = Method(10, ReturnedArgumentsKit.Void, Pair, Ref(Pair), Number);
    private static readonly MethodInstanceModel Member = Method(9, isStatic: false, ReturnedArgumentsKit.Void, Number);

    [Fact]
    public void AnArgumentThatPathsMeetWithGetsALocal()
    {
        var kept = Keep(new CilBuilder().Load(0).Chosen().Call(Take).Return());

        Assert.Equal(["LoadLocal 0", "LoadArgument 1", "BranchIfTrue", "LoadInt32", "Branch", "LoadInt32", "StoreLocal 4", "LoadLocal 4", "Call M1", "Return"], Lines(kept));
        Assert.Equal(Number, kept.LocalSignatureTypes[4]);
        Assert.Equal(CliValueKind.I4, kept.Locals[4]);
    }

    // All that are over the struct do, in their order, and what is pushed last stays after them.
    [Fact]
    public void SeveralArgumentsGetALocalEach()
    {
        Assert.Equal(["StoreLocal 4", "StoreLocal 5", "LoadLocal 5", "LoadLocal 4", "Call M7"],
            Lines(Keep(new CilBuilder().Load(0).Chosen("a").Chosen("b").Call(TakeNumbers).Return()))[^6..^1]);
        Assert.Equal(["StoreLocal 4", "LoadLocal 4", "LoadInt32", "Call M7"],
            Lines(Keep(new CilBuilder().Load(0).Chosen().Constant(3).Call(TakeNumbers).Return()))[^5..^1]);
        Assert.Equal(["StoreLocal 5", "LoadLocal 5", "Call M1"],
            Lines(Keep(new CilBuilder().Load(0).Chosen("a").Call(Take).Load(1).Chosen("b").Call(Take).Return()))[^4..^1]);
    }

    // The struct cannot wait for a call or for what may throw.
    [Fact]
    public void AnArgumentThatCodeBetweenComputesGetsALocal()
    {
        Assert.Equal(["LoadLocal 0", "Call M3", "StoreLocal 4", "LoadLocal 4", "Call M1", "Return"], Lines(Keep(new CilBuilder().Load(0).Call(Make).Call(Take).Return())));
        Assert.Equal(["LoadLocal 0", "LoadInt32", "LoadInt32", "Divide", "StoreLocal 4", "LoadLocal 4", "Call M1", "Return"],
            Lines(Keep(new CilBuilder().Load(0).Constant(6).Constant(2).Op(CilOperation.Divide).Call(Take).Return())));
    }

    // A constant under the computed argument, or an address, is pushed again and needs no local.
    [Fact]
    public void APushUnderItMovesToTheCall()
    {
        Assert.Equal(["LoadLocal 0", "Call M3", "StoreLocal 4", "LoadInt32", "LoadLocal 4", "Call M7", "Return"],
            Lines(Keep(new CilBuilder().Load(0).Constant(5).Call(Make).Call(TakeNumbers).Return())));
        var kept = Keep(new CilBuilder().Load(0).Address(1).Call(Make).Call(TakeInto).Return());
        Assert.Equal(["LoadLocal 0", "Call M3", "StoreLocal 4", "LoadLocalAddress 1", "LoadLocal 4", "Call M10", "Return"], Lines(kept));
        Assert.Equal([Number], kept.LocalSignatureTypes[4..]);
    }

    // One before a branch does too, though nothing is computed.
    [Fact]
    public void APushThatABranchFollowsMoves() =>
        Assert.Equal(["LoadLocal 0", "LoadArgument 1", "BranchIfTrue", "Nop", "LoadInt32", "LoadInt32", "Call M7", "Return"],
            Lines(Keep(new CilBuilder().Load(0).Constant(5).Argument(1).Branch(CilOperation.BranchIfTrue, "end").Op(CilOperation.Nop).Label("end").Constant(6)
                .Call(TakeNumbers).Return())));

    // In one block, with nothing that calls or throws between, the struct is taken from where it was loaded.
    [Fact]
    public void WhereNothingComesBetweenNothingChanges()
    {
        AssertStays(new CilBuilder().Load(0).Constant(1).Constant(2).Op(CilOperation.Add).Call(Take).Return());
        AssertStays(new CilBuilder().Call(Make).Op(CilOperation.Pop).Load(0).Constant(1).Constant(2).Op(CilOperation.Add).Call(Take).Return());
        AssertStays(new CilBuilder().Load(0).Constant(1).Call(Take).Return());
        AssertStays(new CilBuilder().Constant(1).Op(CilOperation.Pop).Return());
    }

    [Fact]
    public void WhatDoesNotLetTheStructMoveStays()
    {
        // A struct made on the stack is over the one that waits.
        AssertStays(new CilBuilder().Load(0).Call(PairOf).Chosen().Call(TakeTwo).Return());
        // The struct under the number is not a loaded one.
        AssertStays(new CilBuilder().Load(1).Op(CilOperation.Pop).Call(PairOf).Chosen().Call(Take).Return());
        // Code that no path reaches, and an argument of a call without a struct.
        AssertStays(new CilBuilder().Return().Load(0).Chosen().Call(Take).Return());
        AssertStays(new CilBuilder().Load(0).Op(CilOperation.Pop).Op(CilOperation.LoadNull).Chosen().Call(Member).Return());
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var (entries, structs, pushes) = (new NonFallthroughEntryFinder(), Movable(), new LastPushFinder());
        Assert.Throws<ArgumentNullException>(() => new ComputedArgumentKeeper(null!, structs, pushes));
        Assert.Throws<ArgumentNullException>(() => new ComputedArgumentKeeper(entries, null!, pushes));
        Assert.Throws<ArgumentNullException>(() => new ComputedArgumentKeeper(entries, structs, null!));
        Assert.Throws<ArgumentNullException>(() => Keeper().Keep(null!));
    }

    private static CilMethodBody Keep(CilBuilder code) => Keeper().Keep(Read(code));

    private static void AssertStays(CilBuilder code)
    {
        var body = Read(code);
        Assert.Same(body.Body, Keeper().Keep(body));
    }
}
