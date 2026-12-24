// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Analysis.NullChecks.ByRefs;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs.ByRefFixture;

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs;

public sealed class LinearResultReaderTests
{
    private static readonly LinearValue I = LinearValue.Of(Argument(0));
    private static readonly LinearValue J = LinearValue.Of(Argument(1));

    [Fact]
    public void AConstantIsItsValue()
    {
        Assert.Equal(LinearValue.Of(7), Read(Constant(7), 4));
        Assert.Equal(LinearValue.Of(-9), Read(Op(CilOperation.LoadInt64, new CilOperand.ConstantI8(-9)), 4));
        Assert.Null(Read(Op(CilOperation.Nop), 4));
    }

    // From the kind it converts, whether a slot's value and constants of 5 and -5 convert.
    [Theory]
    [InlineData(CilOperation.ConvertNativeInt, Native, 8, true, true, true)]
    [InlineData(CilOperation.ConvertNativeInt, Int, 4, true, true, true)]
    [InlineData(CilOperation.ConvertNativeUInt, Int, 4, true, true, true)]
    [InlineData(CilOperation.ConvertNativeInt, Int, 8, false, true, true)]
    [InlineData(CilOperation.ConvertNativeUInt, Int, 8, false, true, false)]
    [InlineData(CilOperation.ConvertNativeInt, Long, 4, false, true, true)]
    [InlineData(CilOperation.ConvertNativeInt, CliValueKind.F8, 4, false, false, false)]
    public void AConversionToNativeWidthKeepsWhatItDoesNotChange(
        CilOperation conversion, CliValueKind from, int size, bool slot, bool positive, bool negative)
    {
        Assert.Equal(slot ? I : null, Convert(I));
        Assert.Equal(positive ? LinearValue.Of(5) : null, Convert(LinearValue.Of(5)));
        Assert.Equal(negative ? LinearValue.Of(-5) : null, Convert(LinearValue.Of(-5)));
        Assert.Null(Convert(null));

        LinearValue? Convert(LinearValue? value) => Read(Op(conversion), size, (from, value));
    }

    [Theory]
    [InlineData(Native, 8)]
    [InlineData(Address, 8)]
    [InlineData(Int, 4)]
    public void NativeWidthArithmeticIsFollowed(CliValueKind kind, int size)
    {
        Assert.Equal(I.Plus(J), Read(Op(CilOperation.Add), size, (kind, I), (kind, J)));
        Assert.Equal(I.Plus(J.Negated()), Read(Op(CilOperation.Subtract), size, (kind, I), (kind, J)));
        Assert.Equal(I.Times(3), Read(Op(CilOperation.Multiply), size, (kind, I), (kind, LinearValue.Of(3))));
        Assert.Equal(I.Times(3), Read(Op(CilOperation.Multiply), size, (kind, LinearValue.Of(3)), (kind, I)));
        Assert.Null(Read(Op(CilOperation.Multiply), size, (kind, I), (kind, J)));
        Assert.Null(Read(Op(CilOperation.Add), size, (kind, null), (kind, J)));
        Assert.Null(Read(Op(CilOperation.Add), size, (kind, I), (kind, null)));
    }

    // On wasm64 an int32 sum wraps at 32 bits, and only a constant of at least 0 widens to itself.
    [Fact]
    public void AnInt32JoinsWasm64ArithmeticOnlyAsAConstantOfAtLeastZero()
    {
        Assert.Null(Read(Op(CilOperation.Add), 8, (Int, LinearValue.Of(1)), (Int, LinearValue.Of(2))));
        Assert.Equal(I.Plus(LinearValue.Of(0)), Read(Op(CilOperation.Add), 8, (Native, I), (Int, LinearValue.Of(0))));
        Assert.Equal(I.Plus(LinearValue.Of(2)), Read(Op(CilOperation.Add), 8, (Int, LinearValue.Of(2)), (Native, I)));
        Assert.Null(Read(Op(CilOperation.Add), 8, (Native, I), (Int, LinearValue.Of(-1))));
        Assert.Null(Read(Op(CilOperation.Add), 8, (Native, I), (Int, J)));
        Assert.Null(Read(Op(CilOperation.Add), 8, (Native, I), (Int, null)));
        Assert.Null(Read(Op(CilOperation.Add), 4, (Long, I), (Long, J)));
    }

    [Theory]
    [InlineData(RuntimeIntrinsic.UnsafeAs)]
    [InlineData(RuntimeIntrinsic.UnsafeAsRefManaged)]
    public void RetypingKeepsTheAddress(RuntimeIntrinsic retyping)
    {
        Assert.Equal(I, Read(Call(retyping, UInt64Type, Address), 4, (Address, I)));
        Assert.Null(Read(Call(retyping, UInt64Type, CliValueKind.ManagedReference), 4, (CliValueKind.ManagedReference, I)));
    }

    [Fact]
    public void OffsettingAddsTheBytes()
    {
        Assert.Equal(I.Plus(J.Times(8)!.Value), Read(Call(RuntimeIntrinsic.UnsafeAdd, UInt64Type, Address, Native), 8, (Address, I), (Native, J)));
        Assert.Equal(I.Plus(J), Read(Call(RuntimeIntrinsic.UnsafeAddByteOffset, null, Address, Native), 8, (Address, I), (Native, J)));
        Assert.Null(Read(Call(RuntimeIntrinsic.UnsafeAdd, UInt64Type, Address, Native), 8, (Address, null), (Native, J)));
        Assert.Null(Read(Call(RuntimeIntrinsic.UnsafeAdd, UInt64Type, Address, Native), 8, (Address, I), (Native, null)));
        // Past the bound a linear value keeps its numbers in.
        Assert.Null(Read(Call(RuntimeIntrinsic.UnsafeAdd, UInt64Type, Address, Native), 8, (Address, I), (Native, LinearValue.Of(Int128.One << 61))));
        Assert.Null(Read(Call(RuntimeIntrinsic.UnsafeAdd, Pair, Address, Native), 8, (Address, I), (Native, J)));
        Assert.Null(Read(Call(RuntimeIntrinsic.UnsafeAdd, null, Address, Native), 8, (Address, I), (Native, J)));
    }

    [Fact]
    public void AnyOtherCallIsUnknown()
    {
        Assert.Null(Read(Call(RuntimeIntrinsic.NonZeroAddress, UInt64Type, Address), 4, (Address, I)));
        Assert.Null(Read(Call("Other", UInt64Type, Address), 4, (Address, I)));
    }

    [Fact]
    public void AnInstructionItsOriginsAndATargetsSizeAreRequired()
    {
        var reader = new LinearResultReader(new IntrinsicCalls(), 4);

        Assert.Throws<ArgumentNullException>("instruction", () => reader.Read(null!, [], []));
        Assert.Throws<ArgumentNullException>("origins", () => reader.Read(Constant(1), [], null!));
        Assert.Throws<ArgumentNullException>("intrinsicCalls", () => new LinearResultReader(null!, 4));
        Assert.Throws<ArgumentOutOfRangeException>("nativeIntegerSize", () => new LinearResultReader(new IntrinsicCalls(), 2));
    }

    private static LinearValue? Read(CilInstruction instruction, int size, params (CliValueKind Kind, LinearValue? Value)[] stack) =>
        new LinearResultReader(new IntrinsicCalls(), size).Read(instruction, [.. stack.Select(held => held.Kind)],
            [.. stack.Select(held => Valued(held.Value))]);
}
