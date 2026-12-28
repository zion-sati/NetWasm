// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals.FieldLocalsKit;
using static NetWasm.Compiler.Tests.Analysis.Loops.RareBlocks.RareBlockKit;

namespace NetWasm.Compiler.Tests.Analysis.Loops.RareBlocks;

public sealed class UnchangedObjectLoopFinderTests
{
    [Fact]
    public void ALoopThatLoadsAnObjectsFieldAgainIsFound()
    {
        var body = ObjectLoop();

        var found = Baskets.Find(body)!;

        Assert.Equal(6, Assert.Single(Assert.Single(found.Loops).Loads).Variable);
        Assert.Null(Structs.Find(body));
        Assert.Null(Baskets.Find(Loop()));
    }

    // Other loops, and other locals in this one, may be stored.
    [Fact]
    public void AStoreOutsideTheLoopOrOfAnotherLocalIsNoReasonAgainstIt() =>
        Assert.NotNull(Baskets.Find(ObjectLoop(
            ahead: static code => code.Get(7).Set(6).LoadStock(),
            body: static code => RarelyFills(code.Get(6).Set(7)))));

    public static TheoryData<string> Refused() => [.. Loops.Keys];

    [Theory]
    [MemberData(nameof(Refused))]
    public void ALoopWhoseObjectMayBeAnotherOneIsNot(string loop) => Assert.Null(Baskets.Find(Loops[loop]()));

    [Fact]
    public void OnlyTheLoopsWhoseObjectStaysAreFound()
    {
        var body = ObjectBody(static code => Named(Named(code, "first", static inner => inner.Get(7).Set(6)), "second", static inner => inner)
            .Int(0).Return());

        var found = Baskets.Find(body)!;

        Assert.Equal(found.Layout.Instructions.Length - 3, Assert.Single(found.Loops).Loop.End);
    }

    private static CilBuilder Named(CilBuilder code, string name, Func<CilBuilder, CilBuilder> first) =>
        Test(Step(first(code.LoadStock().Branch(CilOperation.Branch, $"{name}.test").Label($"{name}.start")).UnlessFull($"{name}.over")
            .Get(6).Call(Fill).LoadStock().Label($"{name}.over")).Label($"{name}.test")).Branch(CilOperation.BranchIfLessThanSigned, $"{name}.start");

    private static readonly Dictionary<string, Func<CilMethodBody>> Loops = new()
    {
        ["the local stored in the loop"] = static () => ObjectLoop(body: static code => RarelyFills(code.Get(7).Set(6))),
        ["the local stored in the rare block"] = static () =>
            ObjectLoop(body: static code => code.UnlessFull("over").Get(6).Call(Fill).Get(7).Set(6).LoadStock()),
        ["the local's address taken"] = static () => ObjectLoop(ahead: static code => code.Of(6).Drop().LoadStock()),
        // It may refer to the very struct the step stores.
        ["a reference to a struct"] = static () => ObjectLoop() is var body
            ? body with
            {
                Locals = body.Locals.SetItem(6, CliValueKind.ManagedAddress),
                LocalSignatureTypes = body.LocalSignatureTypes.SetItem(6, CliTypeIdentity.ManagedByReference(Basket)),
            } : null!,
    };
}
