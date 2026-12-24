// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using static NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers.ReceiverFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers;

public sealed class ExactAllocationLocalFinderTests
{
    private static (CilOperation, CilOperand?) New(CliTypeIdentity type) =>
        (CilOperation.NewObject, new CilOperand.MethodInstance(Method(type)));

    private static (CilOperation, CilOperand?) Store(int local) => (CilOperation.StoreLocal, new CilOperand.Index(local));

    private static IReadOnlyDictionary<int, ExactLocal> Find((CilOperation, CilOperand?)[] steps, int[] depths, bool constrained = false)
    {
        var body = Body(steps);
        return new ExactAllocationLocalFinder(new Reads(constrained)).Find(body, Producers(body, depths));
    }

    [Fact]
    public void FindsLocalsEveryStoreFillsFromOneClassFollowingCopies()
    {
        var found = Find(
            [New(Derived), Store(0), New(Derived), (CilOperation.Duplicate, null), Store(0), (CilOperation.Pop, null), New(Base), Store(1)],
            [0, 1, 0, 1, 2, 1, 0, 1]);

        Assert.Equal([0, 1], found.Keys.Order());
        Assert.Equal([1, 4], found[0].Stores);
        Assert.Equal(Derived, found[0].Type);
        Assert.Equal([7], found[1].Stores);
        Assert.Equal(Base, found[1].Type);
    }

    [Fact]
    public void RejectsLocalsStoredFromAnotherClassOrAnotherValue()
    {
        Assert.Empty(Find([New(Derived), Store(0), New(Base), Store(0)], [0, 1, 0, 1]));
        Assert.Empty(Find([New(Derived), Store(0), (CilOperation.LoadNull, null), Store(0)], [0, 1, 0, 1]));
        Assert.Empty(Find([New(Value), Store(0)], [0, 1]));
        Assert.Empty(Find([(CilOperation.NewObject, new CilOperand.MethodInstance(Method(Integers))), Store(0)], [0, 1]));
        // The store's producer is not known.
        Assert.Empty(Find([Store(0)], [1]));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void RejectsALocalWhoseAddressIsTakenOtherThanByAConstrainedRead(bool constrained, int expected) =>
        Assert.Equal(expected, Find(
            [New(Derived), Store(0), (CilOperation.LoadLocalAddress, new CilOperand.Index(0))],
            [0, 1, 0], constrained).Count);

    [Fact]
    public void RequiresTheRecognizer() => Assert.Throws<ArgumentNullException>(() => new ExactAllocationLocalFinder(null!));

    private sealed class Reads(bool constrained) : IConstrainedReadRecognizer
    {
        public bool IsRead(ImmutableArray<CilInstruction> instructions, StackSlotProducers producers, int address) => constrained;
    }
}
