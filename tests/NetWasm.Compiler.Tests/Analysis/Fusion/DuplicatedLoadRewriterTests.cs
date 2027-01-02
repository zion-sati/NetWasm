// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class DuplicatedLoadRewriterTests
{
    private static readonly NonFallthroughEntryFinder Entries = new();
    private static readonly StackEffectResolver Effects = new(new OperandMethodResolver());
    private static readonly AddressTakenVariableFinder Addresses = new();

    private static CilMethodBody Rewrite(CilMethodBody body) => new DuplicatedLoadRewriter(Entries, Effects, Addresses).Rewrite(body);

    // new Source { First = 1, Second = 2 }, once the object is a local's.
    [Fact]
    public void ADupOfALoadThatWaitsOnTheStackLoadsItAgain() =>
        Assert.Equal("LoadLocal:0 LoadLocal:0 LoadInt32 StoreField LoadLocal:0 LoadInt32 StoreField StoreLocal:1 Return",
            ShownBodies.Show(Rewrite(Body(new CilBuilder().Load(0)
                .Op(CilOperation.Duplicate).Op(CilOperation.LoadInt32, 1).Access(CilOperation.StoreField, First)
                .Op(CilOperation.Duplicate).Op(CilOperation.LoadInt32, 2).Access(CilOperation.StoreField, First)
                .Local(CilOperation.StoreLocal, 1).Return()))));

    // The local or argument no longer holds, or may no longer hold, what waits.
    [Theory]
    [InlineData(CilOperation.LoadLocal, CilOperation.StoreLocal)]
    [InlineData(CilOperation.LoadArgument, CilOperation.StoreArgument)]
    [InlineData(CilOperation.LoadLocal, CilOperation.LoadLocalAddress)]
    public void ADupOfAVariableThatChangedStays(CilOperation load, CilOperation change)
    {
        var code = new CilBuilder().Local(load, 0);
        code = change == CilOperation.LoadLocalAddress
            ? code.Local(change, 0).Op(CilOperation.Pop)
            : code.Op(CilOperation.LoadNull).Local(change, 0);
        var body = Body(code.Op(CilOperation.Duplicate).Op(CilOperation.Pop).Op(CilOperation.Pop).Return());

        Assert.Same(body, Rewrite(body));
    }

    [Theory]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.LoadArgument)]
    public void ADupOfWhatWasJustLoadedLoadsItAgain(CilOperation load)
    {
        var body = Rewrite(Body(new CilBuilder().Local(load, 2).Op(CilOperation.Duplicate).Op(CilOperation.Duplicate)
            .Op(CilOperation.Pop).Op(CilOperation.Pop).Op(CilOperation.Pop).Return()));

        Assert.All(body.Instructions.Take(3), instruction =>
        {
            Assert.Equal(load, instruction.Operation);
            Assert.Equal(new CilOperand.Index(2), instruction.Operand);
        });
        Assert.Equal([0, 1, 2, 3, 4, 5, 6], body.Instructions.Select(static instruction => instruction.Offset));
    }

    [Fact]
    public void AnyOtherDupStays()
    {
        var none = Body(new CilBuilder().Load(0).Op(CilOperation.Pop).Return());
        var other = Body(new CilBuilder().Op(CilOperation.LoadNull).Op(CilOperation.Duplicate).Op(CilOperation.Pop).Op(CilOperation.Pop).Return());
        // Another path brings a value of its own to the dup.
        var entered = Body(new CilBuilder().Op(CilOperation.LoadNull).Branch(CilOperation.Branch, "dup").Load(0).Label("dup")
            .Op(CilOperation.Duplicate).Op(CilOperation.Pop).Op(CilOperation.Pop).Return());

        Assert.Same(none, Rewrite(none));
        Assert.Same(other, Rewrite(other));
        Assert.Same(entered, Rewrite(entered));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new DuplicatedLoadRewriter(null!, Effects, Addresses));
        Assert.Throws<ArgumentNullException>(() => new DuplicatedLoadRewriter(Entries, null!, Addresses));
        Assert.Throws<ArgumentNullException>(() => new DuplicatedLoadRewriter(Entries, Effects, null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }
}
