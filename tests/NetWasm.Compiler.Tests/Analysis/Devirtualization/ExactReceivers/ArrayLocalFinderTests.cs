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

public sealed class ArrayLocalFinderTests
{
    private static (CilOperation, CilOperand?) Push(CliTypeIdentity? type) =>
        (CilOperation.NewArray, type is null ? null : new CilOperand.TypeIdentity(type));

    private static (CilOperation, CilOperand?) Store(int local) => (CilOperation.StoreLocal, new CilOperand.Index(local));

    private static (CilOperation, CilOperand?) Load(int local) => (CilOperation.LoadLocal, new CilOperand.Index(local));

    // Each value is stored to its local at once.
    private static IEnumerable<int> Stored(params ((CilOperation, CilOperand?) Value, int Local)[] stores) =>
        Find([.. stores.SelectMany(store => ((CilOperation, CilOperand?)[])[store.Value, Store(store.Local)])], [.. Enumerable.Range(0, 2 * stores.Length).Select(static step => step % 2)]).Keys.Order();

    private static IReadOnlyDictionary<int, CliTypeIdentity> Find((CilOperation, CilOperand?)[] steps, params int[] depths)
    {
        var body = Body(steps);
        return new ArrayLocalFinder(new Arrays()).Find(body, Producers(body, depths));
    }

    [Fact]
    public void FindsLocalsEveryStoreFillsWithOneArrayType()
    {
        var found = Find([Push(Integers), Store(0), Push(Integers), Store(0)], 0, 1, 0, 1);

        Assert.Equal(Integers, Assert.Single(found).Value);
    }

    [Fact]
    public void RejectsOtherValuesDifferingTypesAndExposedAddresses()
    {
        Assert.Empty(Find([Push(Integers), Store(0), Push(Longs), Store(0)], 0, 1, 0, 1));
        Assert.Empty(Find([Push(null), Store(0), Push(Integers), Store(0)], 0, 1, 0, 1));
        Assert.Empty(Find([Store(0)], 1));
        Assert.Empty(Find([Push(Integers), Store(0), (CilOperation.LoadLocalAddress, new CilOperand.Index(0))], 0, 1, 0));
    }

    [Fact]
    public void ANullStoredSaysNothingOfTheType()
    {
        var nothing = (CilOperation.LoadNull, (CilOperand?)null);

        Assert.Equal([0], Stored((nothing, 0), (Push(Integers), 0)));
        Assert.Equal([0], Stored((Push(Integers), 0), (nothing, 0)));
        Assert.Empty(Stored((nothing, 0)));
    }

    [Fact]
    public void ACopyOfAnArrayLocalIsOne()
    {
        // Whatever the order, and from two locals of the same type.
        Assert.Equal([0, 1, 2], Stored((Load(1), 2), (Load(0), 1), (Push(Integers), 0)));
        Assert.Equal([0, 1, 2], Stored((Push(Integers), 0), (Push(Integers), 1), (Load(0), 2), (Load(1), 2)));
        Assert.Equal([0, 1], Stored((Push(Integers), 0), (Load(0), 1), (Push(Integers), 1)));
    }

    [Fact]
    public void ACopyOfAnythingElseIsNot()
    {
        Assert.Equal([0], Stored((Push(Integers), 0), (Load(0), 1), (Push(null), 1)));
        Assert.Equal([0, 1], Stored((Push(Integers), 0), (Push(Longs), 1), (Load(0), 2), (Load(1), 2)));
        Assert.Equal([0], Stored((Push(Integers), 0), (Load(0), 1), (Load(3), 1)));
        // Two locals that only take each other's value.
        Assert.Empty(Stored((Load(1), 0), (Load(0), 1)));
        Assert.Empty(Find([Push(Integers), Store(0), Load(0), Store(1), (CilOperation.LoadLocalAddress, new CilOperand.Index(0))], 0, 1, 0, 1, 0));
    }

    [Fact]
    public void RequiresThePushedTypes() => Assert.Throws<ArgumentNullException>(() => new ArrayLocalFinder(null!));

    private sealed class Arrays : IPushedArrayTypeReader
    {
        public CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction, IReadOnlyDictionary<int, CliTypeIdentity> arrayLocals) =>
            instruction.Operand is CilOperand.TypeIdentity type ? type.Value : null;
    }
}
