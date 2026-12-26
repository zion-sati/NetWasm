// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstantVectorTestSupport;

public sealed class ConstantVectorFolderTests
{
    private readonly ConstantVectorFolder _folder = new(new IntrinsicCallReader(new Calls(), new Intrinsics()));

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new ConstantVectorFolder(null!));
        Assert.Throws<ArgumentNullException>(() => _folder.Fold(null!, []));
        Assert.Throws<ArgumentNullException>(() => _folder.Fold(Op(CilOperation.Nop), null!));
    }

    // Each lane wraps by itself: nothing carries into the next one.
    [Theory]
    [InlineData("u1", AddToken, 0x01FF_01FF_01FF_01FFL, 0x0101_0101_0101_0101L, 0x0200_0200_0200_0200L)]
    [InlineData("i2", AddToken, 0x7FFF_FFFF_0001_FFFFL, 0x0001_0001_0001_0002L, unchecked((long)0x8000_0000_0002_0001UL))]
    [InlineData("i4", AddToken, 0x0000_0001_FFFF_FFFFL, 0x0000_0002_0000_0003L, 0x0000_0003_0000_0002L)]
    [InlineData("u8", AddToken, -1L, 5L, 4L)]
    [InlineData("i1", MultiplyToken, 0x02_FF_10_03_02_FF_10_03L, 0x03_02_10_FF_03_02_10_FFL, 0x06_FE_00_FD_06_FE_00_FDL)]
    [InlineData("u4", MultiplyToken, 0x0000_0001_0000_0003L, 0x0404_0404_0404_0404L, 0x0404_0404_0C0C_0C0CL)]
    [InlineData("i8", MultiplyToken, 0x1_0000_0001L, 0x1_0000_0003L, 0x4_0000_0003L)]
    public void SumsAndProductsWrapInEachLane(string element, int token, long left, long right, long expected)
    {
        var folded = _folder.Fold(Call(Operator(token, Lane(element))), [new(7, 7), new(left, 0), new(right, 0)]);

        Assert.Equal(new FoldedVector(new(expected, 0), 2), folded);
        Assert.Equal(new FoldedVector(new(0, expected), 2),
            _folder.Fold(Call(Operator(token, Lane(element))), [new(0, left), new(0, right)]));
    }

    [Theory]
    [InlineData("i4", "u1")]
    [InlineData("i4", "f4")]
    public void AViewKeepsTheBytesOfTheLastConstant(string from, string to) =>
        Assert.Equal(new FoldedVector(new(3, 4), 1), _folder.Fold(Call(Reinterpret(Lane(from), Lane(to))), [new(1, 2), new(3, 4)]));

    // Floating lanes round, a native-sized lane's size is the target's, and a difference is not worked out.
    [Theory]
    [InlineData("f4", AddToken)]
    [InlineData("nativeint", AddToken)]
    [InlineData("i4", SubtractToken)]
    public void OtherArithmeticIsNotFolded(string element, int token) =>
        Assert.Null(_folder.Fold(Call(Operator(token, Lane(element))), [new(1, 2), new(3, 4)]));

    [Fact]
    public void AViewAsNativeSizedIntegersIsNotFolded() =>
        Assert.Null(_folder.Fold(Call(Reinterpret(Lane("i4"), Lane("nativeint"))), [new(1, 2)]));

    [Fact]
    public void ACallThatTakesMoreThanTheConstantsIsNotFolded()
    {
        Assert.Null(_folder.Fold(Call(Operator(AddToken, Lane("i4"))), [new(1, 2)]));
        Assert.Null(_folder.Fold(Call(Reinterpret(Lane("i4"), Lane("u1"))), []));
        Assert.Null(_folder.Fold(Op(CilOperation.Nop), [new(1, 2), new(3, 4)]));
    }
}
