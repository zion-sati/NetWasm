// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.DefaultOrder;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.DefaultOrder;

public sealed class OrderValuesTests
{
    private static readonly OrderOperand IntX = OrderValues.Operand(Primitive("i4", CliValueKind.I4), OrderSide.First)!;
    private static readonly OrderOperand IntY = OrderValues.Operand(Primitive("i4", CliValueKind.I4), OrderSide.Second)!;
    private static readonly OrderOperand ShortX = OrderValues.Operand(Primitive("i2", CliValueKind.I4), OrderSide.First)!;
    private static readonly OrderOperand ShortY = OrderValues.Operand(Primitive("i2", CliValueKind.I4), OrderSide.Second)!;
    private static readonly OrderOperand UIntX = OrderValues.Operand(Primitive("u4", CliValueKind.I4), OrderSide.First)!;
    private static readonly OrderOperand UIntY = OrderValues.Operand(Primitive("u4", CliValueKind.I4), OrderSide.Second)!;

    private static CliTypeIdentity Primitive(string name, CliValueKind kind) => CliTypeIdentity.Primitive(name, kind);

    private static OrderConstant I4(long value) => new(value, CliValueKind.I4);

    private static OrderConstant I8(long value) => new(value, CliValueKind.I8);

    // Each integer type loads with the relations that order it (1 signed, 2 unsigned, 3 both); bool, the floating types
    // and others have none.
    [Theory]
    [InlineData("i1", CliValueKind.I4, 1, true)]
    [InlineData("i2", CliValueKind.I4, 1, true)]
    [InlineData("u1", CliValueKind.I4, 3, true)]
    [InlineData("u2", CliValueKind.I4, 3, true)]
    [InlineData("char", CliValueKind.I4, 3, true)]
    [InlineData("i4", CliValueKind.I4, 1, false)]
    [InlineData("u4", CliValueKind.I4, 2, false)]
    [InlineData("i8", CliValueKind.I8, 1, false)]
    [InlineData("u8", CliValueKind.I8, 2, false)]
    [InlineData("nativeint", CliValueKind.NativeInt, 1, false)]
    [InlineData("nativeuint", CliValueKind.NativeInt, 2, false)]
    public void IntegerElementsLoadWithTheRelationsThatOrderThem(string name, CliValueKind kind, int relations, bool bounded) =>
        Assert.Equal(new OrderOperand(OrderSide.Second, kind, (OrderRelations)relations, bounded),
            OrderValues.Operand(Primitive(name, kind), OrderSide.Second));

    [Theory]
    [InlineData("bool")]
    [InlineData("f4")]
    [InlineData("f8")]
    [InlineData("string")]
    public void OtherElementsHaveNoOrderedOperand(string name) =>
        Assert.Null(OrderValues.Operand(Primitive(name, CliValueKind.I4), OrderSide.First));

    [Theory]
    [InlineData("i4", "i4", true)]
    [InlineData("u2", "char", true)]
    [InlineData("i4", "u4", true)]
    [InlineData("u4", "i4", true)]
    [InlineData("i8", "u8", true)]
    [InlineData("u8", "i8", true)]
    [InlineData("nativeint", "nativeuint", true)]
    [InlineData("nativeuint", "nativeint", true)]
    [InlineData("i2", "char", false)]
    [InlineData("i2", "u2", false)]
    [InlineData("i1", "u1", false)]
    [InlineData("i8", "i4", false)]
    public void AnIndirectLoadReadsAnElementOnlyAsItLoads(string loaded, string element, bool reads) =>
        Assert.Equal(reads, OrderValues.LoadsAsElement(Primitive(loaded, CliValueKind.I4), Primitive(element, CliValueKind.I4)));

    [Fact]
    public void EqualityFollowsTheCaseForComparedValuesAndTheValueForConstants()
    {
        Assert.True(OrderValues.AreEqual(I4(3), I4(3), OrderCase.Less));
        Assert.False(OrderValues.AreEqual(I4(3), I4(4), OrderCase.Less));
        Assert.Null(OrderValues.AreEqual(I4(3), I8(3), OrderCase.Less));
        Assert.True(OrderValues.AreEqual(IntX, IntY, OrderCase.Equal));
        Assert.False(OrderValues.AreEqual(IntX, IntY, OrderCase.Greater));
        Assert.True(OrderValues.AreEqual(IntX, IntX, OrderCase.Less));
        Assert.Null(OrderValues.AreEqual(IntX, ShortY, OrderCase.Equal));
        Assert.False(OrderValues.AreEqual(new OrderSign(1), I4(0), OrderCase.Greater));
        Assert.False(OrderValues.AreEqual(I4(0), new OrderSign(-1), OrderCase.Less));
        Assert.Null(OrderValues.AreEqual(new OrderSign(1), I4(1), OrderCase.Greater));
        Assert.True(OrderValues.AreEqual(new OrderNull(), new OrderNull(), OrderCase.Less));
        Assert.Null(OrderValues.AreEqual(IntX, I4(0), OrderCase.Less));
        Assert.Null(OrderValues.AreEqual(new OrderUnknown(), new OrderUnknown(), OrderCase.Less));
    }

    [Fact]
    public void OrderFollowsTheCaseOnlyUnderTheRelationsThatOrderTheValues()
    {
        Assert.Equal(OrderCase.Less, OrderValues.Compare(IntX, IntY, false, OrderCase.Less));
        Assert.Equal(OrderCase.Greater, OrderValues.Compare(IntY, IntX, false, OrderCase.Less));
        Assert.Equal(OrderCase.Less, OrderValues.Compare(IntY, IntX, false, OrderCase.Greater));
        Assert.Equal(OrderCase.Equal, OrderValues.Compare(IntY, IntX, false, OrderCase.Equal));
        Assert.Null(OrderValues.Compare(IntX, IntY, true, OrderCase.Less));
        Assert.Equal(OrderCase.Greater, OrderValues.Compare(UIntX, UIntY, true, OrderCase.Greater));
        Assert.Null(OrderValues.Compare(UIntX, UIntY, false, OrderCase.Greater));
        Assert.Null(OrderValues.Compare(IntX, UIntY, false, OrderCase.Greater));
        Assert.Null(OrderValues.Compare(IntX, I4(0), false, OrderCase.Greater));
    }

    [Fact]
    public void ConstantsCompareSignedOrUnsignedAtTheirWidth()
    {
        Assert.Equal(OrderCase.Less, OrderValues.Compare(I4(-1), I4(1), false, OrderCase.Equal));
        Assert.Equal(OrderCase.Greater, OrderValues.Compare(I4(-1), I4(1), true, OrderCase.Equal));
        Assert.Equal(OrderCase.Greater, OrderValues.Compare(I8(-1), I8(1), true, OrderCase.Equal));
        Assert.Equal(OrderCase.Equal, OrderValues.Compare(I8(7), I8(7), false, OrderCase.Less));
        Assert.Null(OrderValues.Compare(I4(1), I8(1), false, OrderCase.Less));
    }

    // A nonzero value is above zero unsigned, and as its sign says signed.
    [Fact]
    public void ASignComparesWithZeroByItsSign()
    {
        Assert.Equal(OrderCase.Less, OrderValues.Compare(new OrderSign(-1), I4(0), false, OrderCase.Less));
        Assert.Equal(OrderCase.Greater, OrderValues.Compare(new OrderSign(-1), I4(0), true, OrderCase.Less));
        Assert.Equal(OrderCase.Greater, OrderValues.Compare(I4(0), new OrderSign(-1), false, OrderCase.Less));
        Assert.Equal(OrderCase.Less, OrderValues.Compare(I4(0), new OrderSign(1), false, OrderCase.Greater));
        Assert.Equal(OrderCase.Less, OrderValues.Compare(I4(0), new OrderSign(1), true, OrderCase.Greater));
        Assert.Null(OrderValues.Compare(new OrderSign(1), I4(2), false, OrderCase.Greater));
    }

    [Fact]
    public void TruthIsKnownForConstantsSignsAndNull()
    {
        Assert.True(OrderValues.IsTrue(I4(2)));
        Assert.False(OrderValues.IsTrue(I8(0)));
        Assert.True(OrderValues.IsTrue(new OrderSign(-1)));
        Assert.False(OrderValues.IsTrue(new OrderNull()));
        Assert.Null(OrderValues.IsTrue(IntX));
        Assert.Null(OrderValues.IsTrue(new OrderOperandAddress(OrderSide.First)));
    }

    // Bounded values subtract to their order's sign; int32 ones overflow, so their difference is unknown.
    [Fact]
    public void BoundedValuesSubtractToTheirOrdersSign()
    {
        Assert.Equal(new OrderSign(-1), OrderValues.Combine(CilOperation.Subtract, ShortX, ShortY, OrderCase.Less));
        Assert.Equal(new OrderSign(1), OrderValues.Combine(CilOperation.Subtract, ShortX, ShortY, OrderCase.Greater));
        Assert.Equal(new OrderSign(1), OrderValues.Combine(CilOperation.Subtract, ShortY, ShortX, OrderCase.Less));
        Assert.Equal(I4(0), OrderValues.Combine(CilOperation.Subtract, ShortX, ShortY, OrderCase.Equal));
        Assert.Null(OrderValues.Combine(CilOperation.Subtract, IntX, IntY, OrderCase.Less));
        Assert.Null(OrderValues.Combine(CilOperation.Add, ShortX, ShortY, OrderCase.Less));
        Assert.Null(OrderValues.Combine(CilOperation.Subtract, ShortX, IntY, OrderCase.Less));
        var wide = OrderValues.Convert(CilOperation.ConvertInt64, ShortX)!;
        Assert.Null(OrderValues.Combine(CilOperation.Subtract, wide, OrderValues.Convert(CilOperation.ConvertInt64, ShortY)!, OrderCase.Less));
    }

    [Theory]
    [InlineData(CilOperation.Add, 7, 5, 12)]
    [InlineData(CilOperation.Subtract, 7, 5, 2)]
    [InlineData(CilOperation.Multiply, 7, 5, 35)]
    [InlineData(CilOperation.BitwiseAnd, 6, 3, 2)]
    [InlineData(CilOperation.BitwiseOr, 6, 3, 7)]
    [InlineData(CilOperation.BitwiseXor, 6, 3, 5)]
    public void ConstantsCombine(CilOperation operation, int left, int right, int expected) =>
        Assert.Equal(I4(expected), OrderValues.Combine(operation, I4(left), I4(right), OrderCase.Less));

    [Fact]
    public void Int32ConstantsWrapAndOtherOperationsDecline()
    {
        Assert.Equal(I4(int.MinValue), OrderValues.Combine(CilOperation.Add, I4(int.MaxValue), I4(1), OrderCase.Less));
        Assert.Equal(I8((long)int.MaxValue + 1), OrderValues.Combine(CilOperation.Add, I8(int.MaxValue), I8(1), OrderCase.Less));
        Assert.Null(OrderValues.Combine(CilOperation.Divide, I4(6), I4(3), OrderCase.Less));
        Assert.Null(OrderValues.Combine(CilOperation.Add, I4(6), I8(3), OrderCase.Less));
    }

    [Fact]
    public void NegationFlipsASignAndComplementsConstants()
    {
        Assert.Equal(new OrderSign(1), OrderValues.Apply(CilOperation.Negate, new OrderSign(-1)));
        Assert.Equal(I4(-5), OrderValues.Apply(CilOperation.Negate, I4(5)));
        Assert.Equal(I4(int.MinValue), OrderValues.Apply(CilOperation.Negate, I4(int.MinValue)));
        Assert.Equal(I8(long.MinValue), OrderValues.Apply(CilOperation.Negate, I8(long.MinValue)));
        Assert.Equal(I4(-6), OrderValues.Apply(CilOperation.OnesComplement, I4(5)));
        Assert.Null(OrderValues.Apply(CilOperation.OnesComplement, new OrderSign(1)));
        Assert.Null(OrderValues.Apply(CilOperation.Negate, IntX));
    }

    [Fact]
    public void ConstantsConvertAsTheStackDoes()
    {
        Assert.Equal(I4(-1), OrderValues.Convert(CilOperation.ConvertInt32, I8(0xFFFF_FFFF)));
        Assert.Equal(I4(-1), OrderValues.Convert(CilOperation.ConvertInt32Unsigned, I8(-1)));
        Assert.Equal(I8(-1), OrderValues.Convert(CilOperation.ConvertInt64, I4(-1)));
        Assert.Equal(I8(0xFFFF_FFFF), OrderValues.Convert(CilOperation.ConvertInt64Unsigned, I4(-1)));
        Assert.Equal(I8(-1), OrderValues.Convert(CilOperation.ConvertInt64Unsigned, I8(-1)));
        Assert.Null(OrderValues.Convert(CilOperation.ConvertNativeInt, I4(1)));
    }

    // Sign extension keeps every relation; zero extension makes an unsigned value orderable signed too and leaves a
    // signed one none.
    [Fact]
    public void WideningKeepsTheRelationsThatStillOrder()
    {
        Assert.Equal(IntX with { Kind = CliValueKind.I8 }, OrderValues.Convert(CilOperation.ConvertInt64, IntX));
        Assert.Equal(UIntX with { Kind = CliValueKind.I8 }, OrderValues.Convert(CilOperation.ConvertInt64, UIntX));
        Assert.Equal(UIntX with { Kind = CliValueKind.I8, Relations = OrderRelations.Signed | OrderRelations.Unsigned },
            OrderValues.Convert(CilOperation.ConvertInt64Unsigned, UIntX));
        Assert.Equal(IntX with { Kind = CliValueKind.I8, Relations = OrderRelations.None },
            OrderValues.Convert(CilOperation.ConvertInt64Unsigned, IntX));
        var wide = OrderValues.Convert(CilOperation.ConvertInt64, IntX)!;
        Assert.Same(wide, OrderValues.Convert(CilOperation.ConvertInt64, wide));
        Assert.Same(wide, OrderValues.Convert(CilOperation.ConvertInt64Unsigned, wide));
        Assert.Null(OrderValues.Convert(CilOperation.ConvertInt32, wide));
        Assert.Same(IntX, OrderValues.Convert(CilOperation.ConvertInt32, IntX));
        Assert.Same(IntX, OrderValues.Convert(CilOperation.ConvertInt32Unsigned, IntX));
    }

    [Fact]
    public void ASignKeepsItsSignThroughInt32AndWidening()
    {
        var sign = new OrderSign(-1);
        Assert.Same(sign, OrderValues.Convert(CilOperation.ConvertInt32, sign));
        Assert.Same(sign, OrderValues.Convert(CilOperation.ConvertInt64, sign));
        Assert.Null(OrderValues.Convert(CilOperation.ConvertInt64Unsigned, sign));
    }

    [Fact]
    public void AResultAnswersACaseByItsSign()
    {
        Assert.True(OrderValues.Answers(I4(-7), OrderCase.Less));
        Assert.False(OrderValues.Answers(I4(0), OrderCase.Less));
        Assert.True(OrderValues.Answers(I4(0), OrderCase.Equal));
        Assert.False(OrderValues.Answers(I4(1), OrderCase.Equal));
        Assert.True(OrderValues.Answers(I4(9), OrderCase.Greater));
        Assert.False(OrderValues.Answers(I4(-1), OrderCase.Greater));
        Assert.True(OrderValues.Answers(new OrderSign(-1), OrderCase.Less));
        Assert.True(OrderValues.Answers(new OrderSign(1), OrderCase.Greater));
        Assert.False(OrderValues.Answers(new OrderSign(1), OrderCase.Less));
        Assert.False(OrderValues.Answers(new OrderSign(-1), OrderCase.Greater));
        Assert.False(OrderValues.Answers(new OrderSign(-1), OrderCase.Equal));
        Assert.False(OrderValues.Answers(I8(-1), OrderCase.Less));
        Assert.False(OrderValues.Answers(IntX, OrderCase.Less));
    }
}
