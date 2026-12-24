// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops.IdempotentLoops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.IdempotentLoops;

public sealed class AddressedLocalTracerTests
{
    private const CilOperation Address = CilOperation.LoadLocalAddress;

    [Fact]
    public void AnAddressOnTheStackIsItsLocal() =>
        Assert.Equal(new AddressedLocal(1, 0), Trace(code => code.Local(Address, 1), [0, 1]));

    [Theory]
    [InlineData(CilOperation.ConvertNativeInt)]
    [InlineData(CilOperation.ConvertNativeUInt)]
    public void AConversionKeepsTheAddress(CilOperation conversion) =>
        Assert.Equal(new AddressedLocal(2, 0), Trace(code => code.Local(Address, 2).Op(conversion), [0, 1, 1]));

    [Fact]
    public void AConstantOffsetOnEitherSideKeepsTheAddress()
    {
        Assert.Equal(new AddressedLocal(1, 0),
            Trace(code => code.Local(Address, 1).Op(CilOperation.LoadInt32, 4).Op(CilOperation.Add), [0, 1, 2, 1]));
        Assert.Equal(new AddressedLocal(1, 1),
            Trace(code => code.Op(CilOperation.LoadInt64, 4).Local(Address, 1).Op(CilOperation.Add), [0, 1, 2, 1]));
    }

    [Theory]
    [InlineData(CilOperation.ConvertNativeInt)]
    [InlineData(CilOperation.ConvertNativeUInt)]
    [InlineData(CilOperation.ConvertNumeric)]
    public void AnOffsetMayBeConverted(CilOperation conversion) => Assert.Equal(new AddressedLocal(1, 0),
        Trace(code => code.Local(Address, 1).Op(CilOperation.LoadInt32, 4).Op(conversion).Op(CilOperation.Add), [0, 1, 2, 2, 1]));

    [Fact]
    public void AnOffsetThatIsNoConstantLosesTheAddress()
    {
        Assert.Null(Trace(code => code.Local(Address, 1).Local(CilOperation.LoadArgument, 0).Op(CilOperation.Add), [0, 1, 2, 1]));
        // The offset's conversion converts a value from before the body.
        Assert.Null(Trace(code => code.Op(CilOperation.ConvertNativeInt).Local(Address, 1).Op(CilOperation.Add), [1, 1, 2, 1]));
    }

    [Fact]
    public void AnOffsetOfAnUnknownValueLosesTheAddress()
    {
        Assert.Null(Trace(code => code.Local(Address, 1).Op(CilOperation.Add), [1, 2, 1]));
        // A dup reads the lower operand, so what pushed that one is unknown.
        Assert.Null(Trace(code => code.Op(CilOperation.LoadInt32, 4).Op(CilOperation.Duplicate).Op(CilOperation.Add), [0, 1, 2, 1]));
    }

    [Fact]
    public void ATemporaryCarriesTheAddressItWasLastGiven() => Assert.Equal(new AddressedLocal(2, 2),
        Trace(code => code.Local(Address, 1).Local(CilOperation.StoreLocal, 3).Local(Address, 2).Local(CilOperation.StoreLocal, 3)
            .Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 4).Local(CilOperation.LoadLocal, 3), [0, 1, 0, 1, 0, 1, 0, 1]));

    [Fact]
    public void ATemporaryStoredBeforeTheBodyIsUnknown() => Assert.Null(Trace(
        code => code.Local(Address, 1).Local(CilOperation.StoreLocal, 3).Local(CilOperation.LoadLocal, 3), [0, 1, 0, 1], first: 2));

    [Fact]
    public void AValueFromAnywhereElseIsNoAddress()
    {
        Assert.Null(Trace(code => code.Local(CilOperation.LoadArgument, 0), [0, 1]));
        Assert.Null(Trace(code => code, [1]));
        // A temporary given a value from before the body.
        Assert.Null(Trace(code => code.Local(CilOperation.StoreLocal, 3).Local(CilOperation.LoadLocal, 3), [1, 0, 1]));
    }

    [Fact]
    public void TheProducersAreRequired() =>
        Assert.Throws<ArgumentNullException>("producers", () => new AddressedLocalTracer().Trace(null!, 0, 0, 0));

    // The code, then a pop, whose operand is traced.
    private static AddressedLocal? Trace(Func<CilBuilder, CilBuilder> write, int[] depths, int first = 0)
    {
        var body = IdempotentLoopFixture.Body(code => write(code).Op(CilOperation.Pop));
        Assert.Equal(body.Instructions.Length, depths.Length);
        return new AddressedLocalTracer().Trace(IdempotentLoopFixture.Producers(body, depths), first, depths.Length - 1, depths[^1] - 1);
    }
}
