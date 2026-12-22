// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Calls through a function pointer.
public sealed class IndirectCallStackRuleTests
{
    [Theory]
    [InlineData(CliValueKind.F8, "F4 I4 I8 NativeInt", "F4 F8")]
    [InlineData(CliValueKind.Void, "I4 I8 NativeInt", "")]
    [InlineData(CliValueKind.Void, "I4 I8 I4", "invalid: I4 is not NativeInt")]
    public void TakesThePointerAboveTheArguments(CliValueKind result, string entry, string left) =>
        Assert.Equal(left, Call(entry, new CilOperand.CallSite(MethodSignatureModel.Create(result, CliValueKind.I4, CliValueKind.I8))));

    [Fact]
    public void ACallNeedsASignature() => Assert.Equal("invalid: calli requires a call-site signature", Call("NativeInt", null));

    private static string Call(string entry, CilOperand? site) =>
        Run(new IndirectCallStackRule(new CountedArguments(), new ExactValues()), CilOperation.CallIndirect, entry, site);
}
