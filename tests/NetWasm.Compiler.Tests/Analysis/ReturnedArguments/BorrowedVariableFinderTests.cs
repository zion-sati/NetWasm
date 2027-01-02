// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.ReturnedArguments;

public sealed class BorrowedVariableFinderTests
{
    private static readonly MethodInstanceModel Write = Method(1, ReturnedArgumentsKit.Void, Ref(Number), Ref(Number));

    [Fact]
    public void AVariableWhoseAddressEveryUseGivesBackIsBorrowed()
    {
        var code = new CilBuilder()
            .Address(0).Op(CilOperation.LoadObject).Op(CilOperation.Pop)
            .Address(0).Op(CilOperation.InitializeObject)
            .Address(0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreObject)
            .Address(0).ArgumentAddress(0).Call(Write)
            .Address(0).ArgumentAddress(0).Call(Write, CilOperation.CallVirtual).Return();

        Assert.Equal([(false, 0), (true, 0)], Find(code).Order());
    }

    // The address stored, taken by something else, still on the stack where paths meet, and passed to a call it outlives; the
    // other uses of the variable do not help.
    [Fact]
    public void AnyOtherUseSharesTheVariable()
    {
        Assert.Empty(Find(new CilBuilder().Address(1).Address(0).Op(CilOperation.StoreObject).Address(0).Op(CilOperation.LoadObject).Op(CilOperation.Pop).Return())
            .Except([(false, 1)]));
        Assert.Empty(Find(new CilBuilder().Address(0).Op(CilOperation.LoadObject).Op(CilOperation.Pop).Address(0).Local(CilOperation.StoreLocal, 1).Return()));
        Assert.Empty(Find(new CilBuilder().Address(0).Op(CilOperation.Call).Return()));
        Assert.Equal([(false, 1)], Find(new CilBuilder().Address(0).Address(1).Call(Write).Return(), (Write, 0)));
    }

    // Something the analysis does not follow takes the address, as where paths meet with it on the stack.
    [Fact]
    public void AnAddressWithUnknownUsesSharesTheVariable()
    {
        var body = Addressed(Body([Number], [Number], new CilBuilder().Address(0).Op(CilOperation.LoadObject).Op(CilOperation.Pop).Return()));
        var finder = new BorrowedVariableFinder(new NamedCalls(), new Lifetimes());

        Assert.Equal([(false, 0)], finder.Find(body));
        Assert.Empty(finder.Find(body with { Origins = body.Origins with { Escaped = ImmutableHashSet.Create(0) } }));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new BorrowedVariableFinder(null!, new Lifetimes()));
        Assert.Throws<ArgumentNullException>(() => new BorrowedVariableFinder(new NamedCalls(), null!));
        Assert.Throws<ArgumentNullException>(() => new BorrowedVariableFinder(new NamedCalls(), new Lifetimes()).Find(null!));
    }

    private static ImmutableHashSet<(bool, int)> Find(CilBuilder code, params (MethodInstanceModel, int)[] outliving) =>
        new BorrowedVariableFinder(new NamedCalls(), new Lifetimes(outliving)).Find(Addressed(Body([Number], [Number, Number], code)));
}
