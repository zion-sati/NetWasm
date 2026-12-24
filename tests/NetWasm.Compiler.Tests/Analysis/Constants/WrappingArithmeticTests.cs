// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// The operations that wrap and never throw, at the width of a long; the other operations are the caller's.
public sealed class WrappingArithmeticTests
{
    [Theory]
    [InlineData(CilOperation.Add, 7L, 5L, 12L)]
    [InlineData(CilOperation.Add, long.MaxValue, 1L, long.MinValue)]
    [InlineData(CilOperation.Subtract, 7L, 5L, 2L)]
    [InlineData(CilOperation.Subtract, long.MinValue, 1L, long.MaxValue)]
    [InlineData(CilOperation.Multiply, 7L, 5L, 35L)]
    [InlineData(CilOperation.Multiply, long.MaxValue, 2L, -2L)]
    [InlineData(CilOperation.BitwiseAnd, 0b1100L, 0b1010L, 0b1000L)]
    [InlineData(CilOperation.BitwiseOr, 0b1100L, 0b1010L, 0b1110L)]
    [InlineData(CilOperation.BitwiseXor, 0b1100L, 0b1010L, 0b0110L)]
    public void TheWrappingOperationsEvaluate(CilOperation operation, long left, long right, long expected) =>
        Assert.Equal(expected, WrappingArithmetic.Evaluate(operation, left, right));

    // Division throws on some operands and a shift's count is masked by the width, so each caller evaluates those.
    [Theory]
    [InlineData(CilOperation.Divide)]
    [InlineData(CilOperation.DivideUnsigned)]
    [InlineData(CilOperation.Remainder)]
    [InlineData(CilOperation.RemainderUnsigned)]
    [InlineData(CilOperation.ShiftLeft)]
    [InlineData(CilOperation.ShiftRightSigned)]
    [InlineData(CilOperation.ShiftRightUnsigned)]
    [InlineData(CilOperation.Negate)]
    [InlineData(CilOperation.Nop)]
    public void AnyOtherOperationHasNoAnswer(CilOperation operation) =>
        Assert.Null(WrappingArithmetic.Evaluate(operation, 7, 2));
}
