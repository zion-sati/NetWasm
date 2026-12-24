// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// A value that int32 and native int coerce for.
public sealed class CoercedValuePopperTests
{
    [Theory]
    [InlineData(CliValueKind.I4, "F4 NativeInt", "F4; 1 NativeInt to I4")]
    [InlineData(CliValueKind.NativeInt, "I4", "; 0 I4 to NativeInt")]
    [InlineData(CliValueKind.I4, "I4", "")]
    [InlineData(CliValueKind.NativeInt, "NativeInt", "")]
    [InlineData(CliValueKind.I8, "I4", "invalid: I4 is not I8")]
    [InlineData(CliValueKind.I4, "I8", "invalid: I8 is not I4")]
    [InlineData(CliValueKind.I4, "", "invalid: evaluation stack underflow")]
    public void CoercesOnlyBetweenInt32AndNativeInt(CliValueKind expected, string entry, string left) =>
        Assert.Equal(left, Run(stack => new CoercedValuePopper(new ExactValues()).Pop(stack, expected), entry));
}
