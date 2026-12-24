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
using static ShownBodies;

public sealed class NewObjectLocalRewriterTests
{
    private readonly Constructions _constructions = new();

    private CilMethodBody Rewrite(CilMethodBody body) =>
        new NewObjectLocalRewriter(new NonFallthroughEntryFinder(), _constructions).Rewrite(body);

    private static CilBuilder New(CilBuilder code) => code.Op(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(1)));

    // Each object used from the stack has a local of its own, after the method's three.
    [Fact]
    public void AnObjectUsedFromTheStackIsStoredFirst()
    {
        var body = Rewrite(Body(New(New(new()).Access(CilOperation.LoadField, First).Op(CilOperation.Pop)).Op(CilOperation.Pop).Return()));

        Assert.Equal("NewObject StoreLocal:3 LoadLocal:3 LoadField Pop NewObject StoreLocal:4 LoadLocal:4 Pop Return", Show(body));
        Assert.Equal([Pair, Pair, Pair, Pair, Pair], body.LocalSignatureTypes);
        Assert.Equal(Enumerable.Repeat(CliValueKind.ManagedReference, 5), body.Locals);
    }

    [Fact]
    public void EachValueOfADupIsLoaded() =>
        Assert.Equal("NewObject StoreLocal:3 LoadLocal:3 LoadLocal:3 Pop Pop Return",
            Show(Rewrite(Body(New(new()).Op(CilOperation.Duplicate).Op(CilOperation.Pop).Op(CilOperation.Pop).Return()))));

    // Another path brings the dup a value of its own.
    [Fact]
    public void ADupAnotherPathReachesCopiesEitherValue()
    {
        var code = new CilBuilder().Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadLocal, 1).Branch(CilOperation.BranchIfTrue, "join").Op(CilOperation.Pop);
        var body = Rewrite(Body(New(code).Label("join").Op(CilOperation.Duplicate).Op(CilOperation.Pop).Op(CilOperation.Pop).Return()));

        Assert.Equal("LoadLocal:0 LoadLocal:1 BranchIfTrue->7 Pop NewObject StoreLocal:3 LoadLocal:3 Duplicate Pop Pop Return", Show(body));
        Assert.Equal(CilOperation.Duplicate, body.Instructions[7].Operation);
    }

    [Fact]
    public void AnObjectStoredAlreadyOrThatEscapesStays()
    {
        foreach (var body in new[]
        {
            Body(new CilBuilder().New(0).Return()),
            Body(New(new()).Op(CilOperation.Throw)),
            Body(New(new()).Return()),
        })
        {
            Assert.Same(body, Rewrite(body));
        }
    }

    [Fact]
    public void AnObjectNoLocalsCanReplaceStays()
    {
        _constructions.Replaceable = false;
        var body = Body(New(new()).Op(CilOperation.Pop).Return());

        Assert.Same(body, Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new NewObjectLocalRewriter(null!, _constructions));
        Assert.Throws<ArgumentNullException>(() => new NewObjectLocalRewriter(new NonFallthroughEntryFinder(), null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }

    private sealed class Constructions : IReplaceableConstructionReader
    {
        public bool Replaceable { get; set; } = true;

        public ReplaceableConstruction? Read(CilInstruction instruction) =>
            Replaceable && instruction.Operation == CilOperation.NewObject ? new(Pair, Constructor(1), []) : null;
    }
}
