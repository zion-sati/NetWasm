// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

using Code = (NetWasm.Compiler.Core.CilOperation Operation, NetWasm.Compiler.Core.CilOperand? Operand, int Height);

// A delegate made for the closure's own cache of it, `<>9__N`, and for nothing else.
public sealed class ClosureDelegateStoreRewriterTests
{
    private static readonly EntityKey Cache = new(Assembly, 0x04000009);
    private static readonly EntityKey Captured = new(Assembly, 0x0400000A);
    private static readonly EntityKey Parent = new(Assembly, 0x0400000B);
    private static readonly MethodInstanceModel Lambda = Method("Lambda", 50, 2, isStatic: false);
    private static readonly MethodInstanceModel Pair = Method(".ctor", 61, 2, isStatic: false, returns: false);

    [Theory]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.LoadArgument)]
    public void ADelegateMadeForTheCacheAloneIsLeftOut(CilOperation load)
    {
        var body = Of([Row(CilOperation.Nop, 0), .. Cached(load), Row(CilOperation.Return, 0)]);

        var rewritten = Rewrite(body);

        Assert.All(rewritten.Instructions[..6], static instruction => Assert.Equal((CilOperation.Nop, new CilOperand.None()), (instruction.Operation, instruction.Operand)));
        Assert.Equal(body.Instructions[6], rewritten.Instructions[6]);
        Assert.Equal(body.Instructions.Select(static instruction => instruction.Offset), rewritten.Instructions.Select(static instruction => instruction.Offset));
    }

    [Fact]
    public void EachSuchDelegateIsLeftOut() =>
        Assert.All(Rewrite(Of([.. Cached(), .. Cached(), Row(CilOperation.Return, 0)])).Instructions[..10],
            static instruction => Assert.Equal(CilOperation.Nop, instruction.Operation));

    // A closure inside another one, reached from it, and nops between the parts.
    [Fact]
    public void AClosureIsFollowedThroughItsParentAndPastNops()
    {
        var parent = new CilOperand.Entity(Parent);
        var rewritten = Rewrite(Of(
        [
            Load(0), Row(CilOperation.LoadField, 1, parent), Row(CilOperation.LoadField, 1, parent), Row(CilOperation.Nop, 1), Load(1),
            Row(CilOperation.LoadField, 2, parent), Row(CilOperation.Nop, 2), Function(), Row(CilOperation.Nop, 3), New(DelegateConstructor), Row(CilOperation.Nop, 2),
            Store(Cache), Row(CilOperation.Return, 0),
        ]));

        Assert.All(rewritten.Instructions[..12], static instruction => Assert.Equal(CilOperation.Nop, instruction.Operation));
    }

    [Theory]
    [InlineData("another field")]
    [InlineData("used besides")]
    [InlineData("another object")]
    [InlineData("an unknown constructor")]
    [InlineData("a virtual function")]
    [InlineData("a target from elsewhere")]
    [InlineData("a closure from elsewhere")]
    [InlineData("nothing before")]
    public void AnythingElseStays(string why)
    {
        var made = Cached();
        Code[] code = why switch
        {
            "another field" => [.. made[..4], Store(Captured)],
            "used besides" => [.. made[..4], Row(CilOperation.Duplicate, 2), Row(CilOperation.StoreLocal, 3, new CilOperand.Index(1)), made[4]],
            "another object" => [.. made[..3], New(Pair), made[4]],
            "an unknown constructor" => [.. made[..3], Row(CilOperation.NewObject, 3), made[4]],
            "a virtual function" => [.. made[..2], Row(CilOperation.LoadVirtualFunction, 2, new CilOperand.MethodInstance(Lambda)), .. made[3..]],
            "a target from elsewhere" => [made[0], Row(CilOperation.LoadNull, 1), .. made[2..]],
            "a closure from elsewhere" => [Row(CilOperation.LoadNull, 0), .. made[1..]],
            _ => [made[4]],
        };
        var body = Of([.. code, Row(CilOperation.Return, 0)]);

        Assert.Same(body, Rewrite(body));
    }

    // Each part missing at the start of a body.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void APartThatIsNotThereIsNotLookedFor(int first)
    {
        var body = Of([.. Cached()[first..], Row(CilOperation.Return, 0)]);

        Assert.Same(body, Rewrite(body));
    }

    // It may be entered at its start alone.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(4, false)]
    public void WhatIsEnteredPartWayStays(int entered, bool leaves)
    {
        var body = Of([.. Cached(), Row(CilOperation.Return, 0)]);

        Assert.Equal(!leaves, ReferenceEquals(body, Rewriter(body.Instructions[entered].Offset).Rewrite(body)));
    }

    [Fact]
    public void PartsAreRequired()
    {
        var (delegates, fields, entries) = (new DelegateMethods(), new Fields(), new Entries());
        Assert.Throws<ArgumentNullException>("calledMethods", () => new ClosureDelegateStoreRewriter(null!, delegates, fields, entries));
        Assert.Throws<ArgumentNullException>("delegateMethods", () => new ClosureDelegateStoreRewriter(Resolver.Instance, null!, fields, entries));
        Assert.Throws<ArgumentNullException>("fields", () => new ClosureDelegateStoreRewriter(Resolver.Instance, delegates, null!, entries));
        Assert.Throws<ArgumentNullException>("entries", () => new ClosureDelegateStoreRewriter(Resolver.Instance, delegates, fields, null!));
        Assert.Throws<ArgumentNullException>("body", () => Rewriter().Rewrite(null!));
    }

    private static ClosureDelegateStoreRewriter Rewriter(params int[] entered) => new(Resolver.Instance, new DelegateMethods(), new Fields(), new Entries(entered));

    private static CilMethodBody Rewrite(CilMethodBody body) => Rewriter().Rewrite(body);

    private static CilMethodBody Of(Code[] rows) => Body(Method("Owner", 1, 2, returns: false), rows) with
    {
        Locals = [CliValueKind.ManagedReference, CliValueKind.ManagedReference],
        LocalSignatureTypes = [Object, Object],
    };

    private static Code[] Cached(CilOperation load = CilOperation.LoadLocal) =>
        [Load(0, load), Load(1, load), Function(), New(DelegateConstructor), Store(Cache)];

    private static Code Load(int height, CilOperation load = CilOperation.LoadLocal) => Row(load, height, new CilOperand.Index(0));

    private static Code Function() => Row(CilOperation.LoadFunction, 2, new CilOperand.MethodInstance(Lambda));

    private static Code New(MethodInstanceModel constructor) => Row(CilOperation.NewObject, 3, new CilOperand.MethodInstance(constructor));

    private static Code Store(EntityKey field) => Row(CilOperation.StoreField, 2, new CilOperand.Entity(field));

    private sealed class Entries(params int[] entered) : INonFallthroughEntryFinder
    {
        public IReadOnlySet<int> Find(CilMethodBody body) => entered.ToHashSet();
    }

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => new(key, new EntityKey(Assembly, 0x02000002),
            key == Cache ? "<>9__0" : key == Captured ? "captured" : "CS$<>8__locals1", CliValueKind.ManagedReference, false);
    }
}
