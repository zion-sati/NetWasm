// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;
using Slot = (bool Argument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.ReturnedArguments;

public sealed class ReturnedArgumentCallFinderTests
{
    private static readonly MethodInstanceModel Two = Method(1, Number, Ref(Number), Ref(Text));

    [Fact]
    public void EachBorrowedVariableACallAloneIsGivenIsLent()
    {
        var found = Assert.Single(Find([Number, Text], new CilBuilder().Address(0).Address(1).Call(Two).Op(CilOperation.Pop).Return()));

        Assert.Equal((2, Two), (found.Call, found.Callee));
        Assert.Equal([new(0, 0, (false, 0), Number), new(1, 1, (false, 1), Text)], found.Lent);
    }

    // An argument that is no variable's address leaves the others, and the receiver is never one.
    [Fact]
    public void OnlySomeArgumentsMayBeLent()
    {
        var found = Assert.Single(Find([Number, Text],
            new CilBuilder().Local(CilOperation.LoadArgument, 0).Address(1).Call(Two).Op(CilOperation.Pop).Return()));
        Assert.Equal([1], found.Lent.Select(static lent => lent.Argument));

        var receiver = Method(2, isStatic: false, ReturnedArgumentsKit.Void, Ref(Number));
        found = Assert.Single(Find([Text, Number], new CilBuilder().Address(0).Address(1).Call(receiver, CilOperation.CallVirtual).Return()));
        Assert.Equal([new(1, 1, (false, 1), Number)], found.Lent);
    }

    [Fact]
    public void AVariableGivenTwiceStaysInMemory()
    {
        var same = Method(3, ReturnedArgumentsKit.Void, Ref(Number), Ref(Number), Ref(Number));
        var found = Assert.Single(Find([Number, Number], new CilBuilder().Address(0).Address(1).Address(0).Call(same).Return()));
        Assert.Equal([1], found.Lent.Select(static lent => lent.Argument));
    }

    // The address at 0 alone: the other variable of the call is still lent.
    [Fact]
    public void AVariableWrittenAfterItsAddressWasLoadedStaysInMemory()
    {
        var code = new CilBuilder().Address(0).Address(1).Call(Two).Op(CilOperation.Pop).Return();

        var found = Assert.Single(Finder(overwritten: [0]).Find(Addressed(Body([], [Number, Text], code))));

        Assert.Equal([1], found.Lent.Select(static lent => lent.Argument));
    }

    // Four values are the most: the result is one, and the struct that would be the fifth stays while a number after it fits.
    [Fact]
    public void TheValuesReturnedAreAtMostFour()
    {
        var many = Method(4, Pair, Ref(Number), Ref(Pair), Ref(Number));
        var found = Assert.Single(Find([Number, Pair, Number],
            new CilBuilder().Address(0).Address(1).Address(2).Call(many).Op(CilOperation.Pop).Return()));
        Assert.Equal([0, 2], found.Lent.Select(static lent => lent.Argument));
    }

    // A variable something else reaches, of another type than the reference's, or in memory; an argument that the callee
    // replaces; and a result that is returned in memory.
    [Fact]
    public void AnyOtherVariableStaysInMemory()
    {
        var one = Method(5, ReturnedArgumentsKit.Void, Ref(Number));
        var code = new CilBuilder().Address(0).Call(one).Return();
        Assert.NotEmpty(Find([Number], code));
        Assert.Empty(Finder(borrowed: []).Find(Addressed(Body([], [Number], new CilBuilder().Address(0).Call(one).Return()))));
        Assert.Empty(Finder(borrowed: [(false, 1)]).Find(Addressed(Body([], [Number], new CilBuilder().Address(0).Call(one).Return()))));
        Assert.Empty(Finder(returnable: false).Find(Addressed(Body([], [Number], new CilBuilder().Address(0).Call(one).Return()))));
        Assert.Empty(Find([Wide], new CilBuilder().Address(0).Call(one).Return()));
        Assert.Empty(Find([Large], new CilBuilder().Address(0).Call(Method(6, ReturnedArgumentsKit.Void, Ref(Large))).Return()));
        Assert.Empty(Find([Number], new CilBuilder().Address(0).Call(Method(7, Large, Ref(Number))).Op(CilOperation.Pop).Return()));
        Assert.Empty(Find([Text], new CilBuilder().Address(0).Call(Method(8, ReturnedArgumentsKit.Void, Text)).Return()));
    }

    // A prefixed call, a virtual one, one of a copy that returns its arguments already, one of a method without copies, one in
    // a try, one no path reaches, and an instruction that names a method without calling it.
    [Fact]
    public void AnyOtherCallKeepsItsArguments()
    {
        var one = Method(5, ReturnedArgumentsKit.Void, Ref(Number));
        var isVirtual = Method(9, isStatic: false, ReturnedArgumentsKit.Void, Ref(Number));
        isVirtual = isVirtual with { Definition = isVirtual.Definition with { IsVirtual = true } };
        var returned = one with { ReturnedArguments = new([0], [Number], one.Signature) };
        Assert.Empty(Find([Number], new CilBuilder().Address(0).Op(CilOperation.Constrained).Call(one).Return()));
        Assert.Empty(Find([Text, Number], new CilBuilder().Address(0).Address(1).Call(isVirtual, CilOperation.CallVirtual).Return()));
        Assert.NotEmpty(Find([Text, Number], new CilBuilder().Address(0).Address(1).Call(isVirtual).Return()));
        Assert.Empty(Find([Number], new CilBuilder().Address(0).Call(returned).Return()));
        Assert.Empty(Finder(copies: false).Find(Addressed(Body([], [Number], new CilBuilder().Address(0).Call(one).Return()))));
        Assert.Empty(Find([Number], new CilBuilder().Return().Address(0).Call(one).Return()));
        Assert.Empty(Find([Number], new CilBuilder().Address(0).Op(CilOperation.LoadVirtualFunction, Calling(one)).Return()));
    }

    [Fact]
    public void ACallInATryKeepsItsArguments()
    {
        var code = new CilBuilder().Address(0).Call(One).Branch(CilOperation.Leave, "end")
            .Op(CilOperation.Pop).Address(0).Call(One).Branch(CilOperation.Leave, "end").Label("end").Return();
        var region = new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 3, 3, 4, new(One.Definition.Key.Assembly, 0x02000001), null);

        // The call in the handler is in no protected block.
        Assert.Equal(5, Assert.Single(Finder().Find(Addressed(Body([], [Number], code, region)))).Call);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentCallFinder(null!, new Copies(true), new Borrowed(null), new Overwritten(), new Returnable(true), new Values(), new Types()));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentCallFinder(new NamedCalls(), null!, new Borrowed(null), new Overwritten(), new Returnable(true), new Values(), new Types()));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentCallFinder(new NamedCalls(), new Copies(true), null!, new Overwritten(), new Returnable(true), new Values(), new Types()));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentCallFinder(new NamedCalls(), new Copies(true), new Borrowed(null), null!, new Returnable(true), new Values(), new Types()));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentCallFinder(new NamedCalls(), new Copies(true), new Borrowed(null), new Overwritten(), null!, new Values(), new Types()));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentCallFinder(new NamedCalls(), new Copies(true), new Borrowed(null), new Overwritten(), new Returnable(true), null!, new Types()));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentCallFinder(new NamedCalls(), new Copies(true), new Borrowed(null), new Overwritten(), new Returnable(true), new Values(), null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));
    }

    private static readonly MethodInstanceModel One = Method(5, ReturnedArgumentsKit.Void, Ref(Number));

    private static ImmutableArray<ReturnedArgumentCall> Find(CliTypeIdentity[] locals, CilBuilder code) =>
        Finder().Find(Addressed(Body([Ref(Number)], locals, code)));

    private static ReturnedArgumentCallFinder Finder(
        Slot[]? borrowed = null, int[]? overwritten = null, bool returnable = true, bool copies = true) =>
        new(new NamedCalls(), new Copies(copies), new Borrowed(borrowed), new Overwritten(overwritten ?? []), new Returnable(returnable), new Values(), new Types());

    // Every variable of the first four, or those given.
    private sealed class Borrowed(Slot[]? variables) : IBorrowedVariableFinder
    {
        public ImmutableHashSet<Slot> Find(AddressedBody body) => [.. variables ?? [(false, 0), (false, 1), (false, 2), (false, 3)]];
    }

    private sealed class Overwritten(params int[] addresses) : IOverwrittenVariableAddressFinder
    {
        public ImmutableHashSet<int> Find(AddressedBody body) => [.. addresses];
    }

    private sealed class Returnable(bool answer) : IReturnableArgumentClassifier
    {
        public bool CanReturn(MethodInstanceModel callee, int argument) => answer;
    }

    private sealed class Copies(bool answer) : IKnownArgumentCopyClassifier
    {
        bool IKnownArgumentCopyClassifier.Copies(MethodInstanceModel callee) => answer;
    }

    private sealed class Values : IReturnedValueCounter
    {
        public int? Count(CliTypeIdentity type) => type == ReturnedArgumentsKit.Void ? 0 : type == Pair ? 2 : type == Large ? null : 1;
    }

    private sealed class Types : ISlotDeclaredTypeReader
    {
        public CliTypeIdentity? Read(CilMethodBody body, (bool IsArgument, int Index) slot) => body.LocalSignatureTypes[slot.Index];
    }
}
