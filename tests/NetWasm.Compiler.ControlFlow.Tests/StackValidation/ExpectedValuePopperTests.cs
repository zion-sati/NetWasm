// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// A value of the kind an instruction needs.
public sealed class ExpectedValuePopperTests
{
    [Theory]
    [InlineData("F4 I4", "F4")]
    [InlineData("I8", "invalid: evaluation stack type mismatch: expected I4, found I8")]
    public void TakesWhatIsCompatible(string entry, string left) =>
        Assert.Equal(left, Run(stack => new ExpectedValuePopper(new StackTypeCompatibilityValidator()).Pop(stack, CliValueKind.I4), entry));
}
