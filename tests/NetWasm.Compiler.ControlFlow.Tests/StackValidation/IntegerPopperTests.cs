// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// One integer.
public sealed class IntegerPopperTests
{
    [Theory]
    [InlineData("I4", "I4")]
    [InlineData("I8", "I8")]
    [InlineData("NativeInt", "NativeInt")]
    [InlineData("F4", "invalid: operation requires an integer operand")]
    [InlineData("ManagedReference", "invalid: operation requires a numeric operand")]
    public void TakesAnIntegerOnly(string entry, string taken) =>
        Assert.Equal(taken, Run(stack => stack.Push(new IntegerPopper().Pop(stack)), entry));
}
