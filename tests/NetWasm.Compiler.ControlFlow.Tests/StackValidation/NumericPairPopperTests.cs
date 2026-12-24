// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Two numbers of arithmetic.
public sealed class NumericPairPopperTests
{
    [Theory]
    [InlineData("I8 I4 I4", "I8 I4")]
    [InlineData("I4 NativeInt", "NativeInt")]
    [InlineData("F8 F8", "F8")]
    [InlineData("I4 F4 F8", "I4 F8; 1 F4 to F8")]
    [InlineData("I4 F8 F4", "I4 F8; 2 F4 to F8")]
    [InlineData("I4 I8", "invalid: numeric operands are incompatible: I4 and I8")]
    [InlineData("ManagedReference I4", "invalid: operation requires a numeric operand")]
    [InlineData("I4 ManagedReference", "invalid: operation requires a numeric operand")]
    public void ConvertsOnlyAFloat32BesideAFloat64(string entry, string left) =>
        Assert.Equal(left, Run(stack => stack.Push(new NumericPairPopper().Pop(stack)), entry));
}
