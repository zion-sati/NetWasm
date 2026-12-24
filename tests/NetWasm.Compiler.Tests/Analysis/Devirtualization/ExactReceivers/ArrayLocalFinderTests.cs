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
        (CilOperation.LoadNull, type is null ? null : new CilOperand.TypeIdentity(type));

    private static (CilOperation, CilOperand?) Store(int local) => (CilOperation.StoreLocal, new CilOperand.Index(local));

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
    public void RequiresThePushedTypes() => Assert.Throws<ArgumentNullException>(() => new ArrayLocalFinder(null!));

    private sealed class Arrays : IPushedArrayTypeReader
    {
        public CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction, IReadOnlyDictionary<int, CliTypeIdentity> arrayLocals) =>
            instruction.Operand is CilOperand.TypeIdentity type ? type.Value : null;
    }
}
