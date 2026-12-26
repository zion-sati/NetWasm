// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Values copied, dropped, chosen and made.
public sealed class ValueStackRuleTests
{
    [Theory]
    [InlineData(CilOperation.Duplicate, "I4 F8", "I4 F8 F8")]
    [InlineData(CilOperation.Duplicate, "", "invalid: evaluation stack underflow")]
    [InlineData(CilOperation.Pop, "I4 F8", "I4")]
    [InlineData(CilOperation.Select, "V128 F4 F4 I4", "V128 F4")]
    [InlineData(CilOperation.Select, "I4 I8 I4", "invalid: select takes two numbers of one kind and an int32 condition: I4, I8, I4")]
    [InlineData(CilOperation.Select, "I4 I4 I8", "invalid: select takes two numbers of one kind and an int32 condition: I4, I4, I8")]
    [InlineData(CilOperation.Select, "I4 V128 I4", "invalid: operation requires a numeric operand")]
    [InlineData(CilOperation.Select, "V128 I4 I4", "invalid: operation requires a numeric operand")]
    [InlineData(CilOperation.ShuffleConstant, "V128", "V128")]
    [InlineData(CilOperation.ShuffleConstant, "I4", "invalid: a constant shuffle takes a vector")]
    [InlineData(CilOperation.ShufflePairConstant, "I4 V128 V128", "I4 V128")]
    [InlineData(CilOperation.ShufflePairConstant, "V128 I4", "invalid: a constant shuffle of a pair takes two vectors")]
    [InlineData(CilOperation.ShufflePairConstant, "I4 V128", "invalid: a constant shuffle of a pair takes two vectors")]
    [InlineData(CilOperation.DefaultValue, "F4", "F4 I8")]
    public void LeavesTheValue(CilOperation operation, string entry, string left) =>
        Assert.Equal(left, Run(new ValueStackRule(), operation, entry, LongType));
}
