// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis.Allocations.BoxedLocals;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.BoxedLocals;

using static Constants.NonNullTestSupport;

public sealed class BoxedLocalFinderTests
{
    internal static readonly MethodInstanceModel Declared = Method(2, returns: Void, isStatic: false, isVirtual: true);
    internal static readonly MethodInstanceModel Own = Method(3, returns: Void, isStatic: false, isVirtual: true, owner: Pair);
    private static readonly CliTypeIdentity Other = CliTypeIdentity.Named(Assembly, "Fixture", "Other", true);
    private readonly Targets _targets = new();
    private readonly References _references = new();

    private BoxedLocalFinder Finder(params CliTypeIdentity[] nullable) =>
        new(new Calls(), _references, new BoxedStructReader(new Nullables(nullable)), _targets, new NonFallthroughEntryFinder(), new LocalUseReader(), Flows());

    private static NonNullBodyFlow Flows() => new(
        new ControlFlowGraphBuilderFactory().Create(),
        new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(new Repository(), new Repository(), new Repository()),
        Flow());

    internal static (CilOperation, CilOperand?) Box(CliTypeIdentity? type = null) => (CilOperation.Box, new CilOperand.TypeIdentity(type ?? Pair));

    internal static (CilOperation, CilOperand?) CallVirtual(MethodInstanceModel? method = null) =>
        (CilOperation.CallVirtual, new CilOperand.MethodInstance(method ?? Declared));

    // Local 0 is the struct, local 1 its box, which a finally tests before it calls it.
    internal static CilMethodBody BoxedThenTested() => Boxing(
        [Null(), StoreLocal(1), LoadLocal(0), Box(), StoreLocal(1), LoadLocal(1), CallVirtual(), LoadLocal(1), Branch(CilOperation.BranchIfFalse, 11),
            LoadLocal(1), CallVirtual(), Ret()]);

    private static CilMethodBody Boxing((CilOperation, CilOperand?)[] code, params CliTypeIdentity[] more) =>
        Body(Method(1, returns: Void, parameters: [Object]), code, locals: [Pair, Object, .. more]).Body;

    [Fact]
    public void ALocalThatHoldsNullOrItsOwnBoxIsFoundWithItsUses()
    {
        var found = Assert.Single(Finder().Find(BoxedThenTested()));

        Assert.Equal((1, Pair), (found.Local, found.Type));
        Assert.Equal([3], found.Boxes);
        Assert.Equal([0], found.Nulls);
        Assert.Equal([(5, Own.CanonicalName), (9, Own.CanonicalName)], found.Calls.Select(static call => (call.Load, call.Method.CanonicalName)));
        Assert.Equal([7], found.Tests);
    }

    [Fact]
    public void ABranchTakenWhereThereIsABoxIsATestToo()
    {
        var found = Assert.Single(Finder().Find(Boxing([Null(), StoreLocal(1), LoadLocal(0), Box(), StoreLocal(1),
            LoadLocal(1), Branch(CilOperation.BranchIfTrue, 8), Ret(), LoadLocal(1), CallVirtual(), Ret()])));

        Assert.Equal([5], found.Tests);
        Assert.Equal([8], found.Calls.Select(static call => call.Load));
    }

    // Each is a use or a store after which the box, or what a call changes in it, would be somewhere else as well.
    [Theory]
    [InlineData("null at the call")]
    [InlineData("loaded for another use")]
    [InlineData("its address is taken")]
    [InlineData("another way to the test")]
    [InlineData("another object is stored")]
    [InlineData("boxes of two types")]
    [InlineData("a nullable type")]
    [InlineData("a method of an interface")]
    [InlineData("no method known")]
    [InlineData("a call with an argument")]
    [InlineData("a call that hands out a reference")]
    [InlineData("a method that is not virtual")]
    [InlineData("a direct call")]
    [InlineData("no method")]
    [InlineData("pinned")]
    public void ALocalUsedInAnyOtherWayStays(string why)
    {
        var argument = Method(4, returns: Void, parameters: [Object], isStatic: false, isVirtual: true);
        CilMethodBody body = why switch
        {
            "null at the call" => Boxing([Null(), StoreLocal(1), Arg(0), Branch(CilOperation.BranchIfFalse, 7), LoadLocal(0), Box(), StoreLocal(1),
                LoadLocal(1), CallVirtual(), Ret()]),
            "loaded for another use" => Boxing([LoadLocal(0), Box(), StoreLocal(1), LoadLocal(1), Pop(), Ret()]),
            "its address is taken" => Boxing([LoadLocal(0), Box(), StoreLocal(1), (CilOperation.LoadLocalAddress, new CilOperand.Index(1)), Pop(), Ret()]),
            "another way to the test" => Boxing([LoadLocal(0), Box(), StoreLocal(1), Arg(0), Arg(0), Branch(CilOperation.BranchIfFalse, 8), Pop(),
                LoadLocal(1), Branch(CilOperation.BranchIfFalse, 9), Ret()]),
            "another object is stored" => Boxing([LoadLocal(0), Box(), StoreLocal(1), Arg(0), StoreLocal(1), Ret()]),
            "boxes of two types" => Boxing([LoadLocal(0), Box(), StoreLocal(1), LoadLocal(2), Box(Other), StoreLocal(1), Ret()], Other),
            "a call with an argument" => Boxing([LoadLocal(0), Box(), StoreLocal(1), LoadLocal(1), Arg(0), CallVirtual(argument), Ret()]),
            "a method that is not virtual" => Boxing(
                [LoadLocal(0), Box(), StoreLocal(1), LoadLocal(1), CallVirtual(Method(5, returns: Void, isStatic: false)), Ret()]),
            "a direct call" => Boxing([LoadLocal(0), Box(), StoreLocal(1), LoadLocal(1), Call(Declared), Ret()]),
            _ => BoxedThenTested(),
        };
        body = why switch { "no method" => body with { MethodInstance = null }, "pinned" => body with { PinnedLocals = [1] }, _ => body };
        _targets.Owner = why switch { "a method of an interface" => Owner, "no method known" => null, _ => Pair };
        _references.HandingOut = why == "a call that hands out a reference" ? Declared.CanonicalName : null;

        Assert.Empty(Finder(why == "a nullable type" ? [Pair] : []).Find(body));
    }

    // A branch to the store brings a value of its own.
    [Fact]
    public void AStoreReachedByABranchIsNotOfTheBoxBeforeIt() => Assert.Empty(Finder().Find(Boxing(
        [Null(), Arg(0), Branch(CilOperation.BranchIfFalse, 6), Pop(), LoadLocal(0), Box(), StoreLocal(1), LoadLocal(1), Branch(CilOperation.BranchIfFalse, 9), Ret()])));

    [Fact]
    public void ABodyWithNoBoxHasNone() => Assert.Empty(Finder().Find(Boxing([Null(), StoreLocal(1), Ret()])));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var (calls, boxes, entries, uses, flows) = (new Calls(), new BoxedStructReader(new Nullables([])), new NonFallthroughEntryFinder(), new LocalUseReader(), Flows());
        Assert.Throws<ArgumentNullException>(() => new BoxedLocalFinder(null!, _references, boxes, _targets, entries, uses, flows));
        Assert.Throws<ArgumentNullException>(() => new BoxedLocalFinder(calls, null!, boxes, _targets, entries, uses, flows));
        Assert.Throws<ArgumentNullException>(() => new BoxedLocalFinder(calls, _references, null!, _targets, entries, uses, flows));
        Assert.Throws<ArgumentNullException>(() => new BoxedLocalFinder(calls, _references, boxes, null!, entries, uses, flows));
        Assert.Throws<ArgumentNullException>(() => new BoxedLocalFinder(calls, _references, boxes, _targets, null!, uses, flows));
        Assert.Throws<ArgumentNullException>(() => new BoxedLocalFinder(calls, _references, boxes, _targets, entries, null!, flows));
        Assert.Throws<ArgumentNullException>(() => new BoxedLocalFinder(calls, _references, boxes, _targets, entries, uses, null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));
    }

    private sealed class Nullables(CliTypeIdentity[] types) : INullableTypeResolver
    {
        public CliTypeIdentity? Resolve(CliTypeIdentity type) => types.Contains(type) ? type : null;
    }

    private sealed class References : IReceiverReferenceClassifier
    {
        internal string? HandingOut { get; set; }

        public bool HandsOut(MethodInstanceModel method) => method.CanonicalName == HandingOut;
    }

    private sealed class Targets : IExactTargetResolver
    {
        internal CliTypeIdentity? Owner { get; set; } = Pair;

        public MethodInstanceModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver) =>
            Owner is null ? null : Method(3, returns: Void, isStatic: false, isVirtual: true, owner: Owner);
    }
}
