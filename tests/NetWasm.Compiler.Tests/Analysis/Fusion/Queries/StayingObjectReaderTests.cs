// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static ObjectReplacementFixtures;

// The instruction after a load takes the object; before a nop, what takes it is not known.
public sealed class StayingObjectReaderTests
{
    private static readonly CilOperand Kept = new CilOperand.MethodInstance(Method(1, "Kept", isStatic: false, Pair));
    private static readonly CilOperand LetGo = new CilOperand.MethodInstance(Method(2, "LetGo", isStatic: false, Pair));

    [Theory]
    [InlineData(CilOperation.Pop, true)]
    [InlineData(CilOperation.LoadField, true)]
    [InlineData(CilOperation.CastClass, true)]
    [InlineData(CilOperation.IsInstance, true)]
    [InlineData(CilOperation.GetObjectType, true)]
    [InlineData(CilOperation.Throw, false)]
    [InlineData(CilOperation.Return, false)]
    public void WhatTakesTheObjectDecides(CilOperation taker, bool stays)
    {
        Assert.Equal(stays ? [0] : [], Read(new CilBuilder().Op(CilOperation.NewObject, Made).Op(taker).Return(), 0));
        Assert.Equal(stays ? [0] : [], Read(new CilBuilder().New(1).Load(1).Op(taker).Return(), 0));
    }

    // One path of a ?? leaves the object on the stack for what follows both; a throw takes it and nothing follows.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnObjectNothingKnownTakesStaysWhereItOutlivesItsBlock(bool outlives) =>
        Assert.Equal(outlives ? [0] : [], Create(new Parts { Outlives = outlives })
            .Read(Body(new CilBuilder().Op(CilOperation.NewObject, Made).Op(CilOperation.Nop).Return()), [0]));

    [Fact]
    public void ACallKeepsTheObjectOrLetsItGo()
    {
        Assert.Equal([0], Read(new CilBuilder().New(1).Load(1).Op(CilOperation.Call, Kept).Return(), 0));
        Assert.Empty(Read(new CilBuilder().New(1).Load(1).Op(CilOperation.Call, LetGo).Return(), 0));
    }

    // A lambda's closure goes with its delegate; an object given to another's constructor is that one's to keep.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyAConstructorWithoutABodyMayLetItGo(bool hasBody)
    {
        var constructor = Constructor(2);
        var operand = new CilOperand.MethodInstance(constructor with { Definition = constructor.Definition with { RelativeVirtualAddress = hasBody ? 1 : 0 } });

        Assert.Equal(hasBody ? [] : [0], Read(new CilBuilder().New(1).Load(1).Op(CilOperation.NewObject, operand).Return(), 0));
    }

    [Fact]
    public void EveryLoadOfItsLocalCounts() =>
        Assert.Equal([6], Read(new CilBuilder().New(1).Load(1).Op(CilOperation.Pop).Load(1).Op(CilOperation.Throw).New(2).Load(2).Op(CilOperation.Pop).Return(), 0, 6));

    // Read again once the copies are gone.
    [Fact]
    public void ACopyIsNotFollowed() => Assert.Equal([0], Read(new CilBuilder().New(1).Load(1).Local(CilOperation.StoreLocal, 2).Return(), 0));

    // The store that another path enters may store another value.
    [Fact]
    public void AStoreAPathEntersIsNotTheObjectsOwn()
    {
        var parts = new Parts { Entered = [1] };

        Assert.Equal([0], Create(parts).Read(Body(new CilBuilder().New(1).Load(1).Op(CilOperation.Throw)), [0]));
    }

    [Fact]
    public void WithoutConstructionsNothingIsRead() => Assert.Empty(Create(new Parts { MayRead = false }).Read(Body(new CilBuilder().Return()), []));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var parts = new Parts();

        Assert.Throws<ArgumentNullException>("entries", () => new StayingObjectReader(null!, parts, parts, parts, parts, parts));
        Assert.Throws<ArgumentNullException>("methods", () => new StayingObjectReader(parts, null!, parts, parts, parts, parts));
        Assert.Throws<ArgumentNullException>("holds", () => new StayingObjectReader(parts, parts, null!, parts, parts, parts));
        Assert.Throws<ArgumentNullException>("takers", () => new StayingObjectReader(parts, parts, parts, null!, parts, parts));
        Assert.Throws<ArgumentNullException>("classifier", () => new StayingObjectReader(parts, parts, parts, parts, null!, parts));
        Assert.Throws<ArgumentNullException>("passages", () => new StayingObjectReader(parts, parts, parts, parts, parts, null!));
        Assert.Throws<ArgumentNullException>("body", () => Create(parts).Read(null!, []));
        Assert.Throws<ArgumentNullException>("constructions", () => Create(parts).Read(Body(new CilBuilder().Return()), null!));
    }

    private static CilOperand Made => new CilOperand.MethodInstance(Constructor(1));

    private static IReadOnlyList<int> Read(CilBuilder code, params int[] constructions) => Create(new Parts()).Read(Body(code), constructions);

    private static StayingObjectReader Create(Parts parts) => new(parts, parts, parts, parts, parts, parts);

    private sealed class Parts : INonFallthroughEntryFinder, IObjectReplacementMethodReader, IStackHoldReader, IStackValueTakerFinder, IObjectConsumerClassifier, IObjectPassageReader
    {
        public int[] Entered { get; init; } = [];

        public bool MayRead { get; init; } = true;

        public bool Outlives { get; init; }

        public bool OutlivesBlock(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entries, int producer) => Outlives;

        IReadOnlySet<int> INonFallthroughEntryFinder.Find(CilMethodBody body) => Entered.ToHashSet();

        public ObjectReplacementMethod Read(CilMethodBody body, IReadOnlySet<int> entries)
        {
            Assert.True(MayRead);
            return Facts(body) with { Entries = entries };
        }

        public StackValueTaker? Find(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entries, int producer, int above = 0) =>
            instructions[producer + 1].Operation == CilOperation.Nop ? null : new(producer + 1, 0);

        public ObjectArgumentUse? Classify(ObjectReplacementMethod method, int load, int consumer, CliTypeIdentity exactType)
        {
            Assert.Equal(Pair, exactType);
            return method.Body.Instructions[consumer].Operation switch
            {
                CilOperation.Pop => new(ObjectArgumentUseKind.Looked, load),
                CilOperation.LoadField => new(ObjectArgumentUseKind.Field, load),
                CilOperation.Return => new(ObjectArgumentUseKind.Returned, load),
                CilOperation.Call => new(ObjectArgumentUseKind.Passed, load),
                _ => null,
            };
        }

        public ObjectCall? Read(ObjectReplacementMethod method, int load, CliTypeIdentity exactType) =>
            method.Body.Instructions[load + 1].Operand == Kept ? new(load + 1, Constructor(1), 0) : null;
    }
}
