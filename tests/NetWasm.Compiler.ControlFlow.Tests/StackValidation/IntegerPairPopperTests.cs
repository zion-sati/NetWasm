// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Two integers of arithmetic.
public sealed class IntegerPairPopperTests
{
    [Theory]
    [InlineData(CliValueKind.NativeInt, "NativeInt")]
    [InlineData(CliValueKind.F8, "invalid: bitwise operation requires an integer operand")]
    public void ThePairCombinesToAnInteger(CliValueKind combined, string taken) =>
        Assert.Equal(taken, Run(stack => stack.Push(new IntegerPairPopper(new Numbers(combined)).Pop(stack)), ""));

    private sealed class Numbers(CliValueKind combined) : INumericPairPopper
    {
        public CliValueKind Pop(EvaluationStack stack) => combined;
    }
}
