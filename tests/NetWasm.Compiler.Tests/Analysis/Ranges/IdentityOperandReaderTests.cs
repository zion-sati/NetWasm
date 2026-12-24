// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Ranges.RangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Ranges;

public sealed class IdentityOperandReaderTests
{
    private static RangeValue? Read(CilOperation operation, params RangeValue[] stack) =>
        new IdentityOperandReader().Read(operation, Stack(stack));

    private static readonly RangeValue Zero = Value(0, 0, slot: 1);
    private static readonly RangeValue One = Value(1, 1, slot: 2);
    private static readonly RangeValue Bit = Value(0, 1, slot: 3);
    private static readonly RangeValue Wide = Value(-1, 7, slot: 4);
    private static readonly RangeValue Unknown = new(null, 5);

    [Fact]
    public void OrWithZeroIsTheOtherValue()
    {
        Assert.Equal(Wide, Read(CilOperation.BitwiseOr, Wide, Zero));
        Assert.Equal(Wide, Read(CilOperation.BitwiseOr, Zero, Wide));
        Assert.Null(Read(CilOperation.BitwiseOr, Wide, One));
    }

    [Fact]
    public void AndOfAZeroOrOneWithAnOddConstantIsThatValue()
    {
        Assert.Equal(Bit, Read(CilOperation.BitwiseAnd, Bit, One));
        Assert.Equal(Bit, Read(CilOperation.BitwiseAnd, Value(3, 3), Bit));
        Assert.Null(Read(CilOperation.BitwiseAnd, Bit, Zero));
        Assert.Null(Read(CilOperation.BitwiseAnd, Bit, Wide));
        Assert.Null(Read(CilOperation.BitwiseAnd, Unknown, One));
        Assert.Null(Read(CilOperation.BitwiseAnd, Wide, One));
        Assert.Null(Read(CilOperation.BitwiseAnd, Value(0, 2), One));
        Assert.Null(Read(CilOperation.BitwiseAnd, One, Unknown));
    }

    [Fact]
    public void AValueWithoutARangeIsNoZero() => Assert.Null(Read(CilOperation.BitwiseOr, Unknown, Unknown));

    [Fact]
    public void NothingElseIsAnIdentity()
    {
        Assert.Null(Read(CilOperation.Add, Wide, Zero));
        Assert.Null(Read(CilOperation.BitwiseOr, Zero));
    }
}
