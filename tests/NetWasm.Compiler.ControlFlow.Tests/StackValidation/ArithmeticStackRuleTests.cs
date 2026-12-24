// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Which numbers each operation takes: F4 tells a pair of numbers, I8 a pair of integers and I4 one integer.
public sealed class ArithmeticStackRuleTests
{
    [Theory]
    [InlineData(CilOperation.Multiply, "F8 F8", "F4")]
    [InlineData(CilOperation.Divide, "F8 F8", "F4")]
    [InlineData(CilOperation.Remainder, "F8 F8", "F4")]
    [InlineData(CilOperation.DivideUnsigned, "F8 F8", "I8")]
    [InlineData(CilOperation.RemainderUnsigned, "F8 F8", "I8")]
    [InlineData(CilOperation.AddChecked, "F8 F8", "I8")]
    [InlineData(CilOperation.SubtractChecked, "F8 F8", "I8")]
    [InlineData(CilOperation.MultiplyChecked, "F8 F8", "I8")]
    [InlineData(CilOperation.MultiplyCheckedUnsigned, "F8 F8", "I8")]
    [InlineData(CilOperation.BitwiseAnd, "F8 F8", "I8")]
    [InlineData(CilOperation.BitwiseOr, "F8 F8", "I8")]
    [InlineData(CilOperation.BitwiseXor, "F8 F8", "I8")]
    [InlineData(CilOperation.Negate, "F8 F8", "F8 F8")]
    [InlineData(CilOperation.Negate, "ManagedAddress", "invalid: operation requires a numeric operand")]
    [InlineData(CilOperation.OnesComplement, "F8 F8", "F8 I4")]
    public void TakesTheNumbersItsTableAllows(CilOperation operation, string entry, string left) =>
        Assert.Equal(left, Run(new ArithmeticStackRule(new AnyNumbers(), new AnyIntegers(), new AnyInteger()), operation, entry));
}
