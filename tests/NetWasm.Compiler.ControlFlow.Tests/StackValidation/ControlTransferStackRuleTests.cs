// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Transfers of control without a condition.
public sealed class ControlTransferStackRuleTests
{
    private readonly ControlTransferStackRule _rule = new(new ExactStores(), new ExactValues());

    [Theory]
    [InlineData(CilOperation.Nop, "I4", "I4")]
    [InlineData(CilOperation.Break, "I4", "I4")]
    [InlineData(CilOperation.Branch, "I4", "I4")]
    [InlineData(CilOperation.Throw, "I4 ManagedReference", "")]
    [InlineData(CilOperation.Throw, "I4", "invalid: I4 is not ManagedReference")]
    [InlineData(CilOperation.Rethrow, "I4", "")]
    [InlineData(CilOperation.Leave, "I4", "")]
    [InlineData(CilOperation.EndFinally, "", "")]
    [InlineData(CilOperation.EndFinally, "I4", "invalid: evaluation stack is not empty at control transfer")]
    [InlineData(CilOperation.EndFilter, "I4", "")]
    [InlineData(CilOperation.EndFilter, "I8", "invalid: I8 is not I4")]
    [InlineData(CilOperation.EndFilter, "I4 I4", "invalid: evaluation stack is not empty at control transfer")]
    [InlineData(CilOperation.Return, "", "")]
    [InlineData(CilOperation.Return, "I4", "invalid: evaluation stack is not empty at return")]
    public void LeavesTheStackItsTransferNeeds(CilOperation operation, string entry, string left) =>
        Assert.Equal(left, Run(_rule, operation, entry));

    [Fact]
    public void AReturnTakesTheResultOfTheMethodOrOfItsInstance()
    {
        var body = Body(CliValueKind.I4, 8, [], I(0, CilOperation.Return));
        var instance = new MethodInstanceModel(body.Method, Long, [], MethodSignatureModel.Create(CliValueKind.F8));

        Assert.Equal("", Run(_rule.Apply, "I4", body));
        Assert.Equal("invalid: I8 does not coerce to I4", Run(_rule.Apply, "I8", body));
        Assert.Equal("invalid: evaluation stack is not empty at return", Run(_rule.Apply, "I8 I4", body));
        Assert.Equal("", Run(_rule.Apply, "F8", body with { MethodInstance = instance }));
    }
}
