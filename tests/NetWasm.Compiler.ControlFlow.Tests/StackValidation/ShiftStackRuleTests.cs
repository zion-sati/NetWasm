// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Shifts.
public sealed class ShiftStackRuleTests
{
    [Theory]
    [InlineData(CilOperation.ShiftLeft, "I8 I4", "I8")]
    [InlineData(CilOperation.ShiftRightSigned, "F4 I8 NativeInt", "F4 I8; 2 NativeInt to I4")]
    [InlineData(CilOperation.ShiftRightUnsigned, "I4 I8", "invalid: shift count requires an int32 or native integer")]
    public void ANativeIntCountNarrows(CilOperation operation, string entry, string left) =>
        Assert.Equal(left, Run(new ShiftStackRule(new Top()), operation, entry));

    private sealed class Top : IIntegerPopper
    {
        public CliValueKind Pop(EvaluationStack stack) => stack.Pop();
    }
}
