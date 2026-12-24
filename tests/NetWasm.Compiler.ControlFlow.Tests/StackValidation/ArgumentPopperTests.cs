// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// A call's arguments.
public sealed class ArgumentPopperTests
{
    [Theory]
    [InlineData("F4 I4 I8", "F4")]
    [InlineData("I8 I4", "invalid: I4 does not coerce to I8")]
    public void TakesTheLastArgumentFirst(string entry, string left) =>
        Assert.Equal(left, Run(stack => new ArgumentPopper(new ExactStores()).Pop(stack, [CliValueKind.I4, CliValueKind.I8]), entry));
}
