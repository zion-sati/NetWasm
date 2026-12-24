// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Direct and virtual calls. The method's arguments are taken by their number.
public sealed class CallStackRuleTests
{
    private readonly CountedArguments _arguments = new();

    [Theory]
    [InlineData(CilOperation.Call, true, "F4 I4", "F4 I4")]
    [InlineData(CilOperation.CallVirtual, true, "I4", "invalid: callvirt targets a static method")]
    [InlineData(CilOperation.CallVirtual, false, "F4 ManagedReference I4", "F4 I4")]
    [InlineData(CilOperation.Call, false, "ManagedAddress I4", "invalid: ManagedAddress is not ManagedReference")]
    public void TakesTheReceiverBeneathTheArguments(CilOperation operation, bool isStatic, string entry, string left)
    {
        Assert.Equal(left, Call(operation, new CilOperand.Entity(isStatic ? StaticCallKey : InstanceCallKey), entry));
        Assert.Equal("I4", _arguments.Taken);
    }

    [Fact]
    public void AValueTypesReceiverIsItsAddress()
    {
        var target = new FakeProgram().GetMethod(InstanceCallKey);
        var noResult = MethodSignatureModel.Create(CliValueKind.Void);

        Assert.Equal("I4", Call(CilOperation.Call, new CilOperand.Entity(ValueInstanceCallKey), "ManagedAddress"));
        Assert.Equal("", Call(CilOperation.Call, new CilOperand.MethodInstance(new(target, Long, [], noResult)), "ManagedAddress"));
        Assert.Equal("", Call(CilOperation.Call,
            new CilOperand.MethodInstance(new(target, CliTypeIdentity.SzArray(Long), [], noResult)), "ManagedReference"));
    }

    [Fact]
    public void AConstrainedCallsReceiverIsAnAddress() =>
        Assert.Equal("I4", Call(CilOperation.CallVirtual, new CilOperand.Entity(InstanceCallKey), "ManagedAddress I4", CilOperation.Constrained));

    private string Call(CilOperation operation, CilOperand target, string entry, CilOperation before = CilOperation.Nop)
    {
        var program = new FakeProgram();
        var rule = new CallStackRule(program, new MethodTargetReader(program), _arguments, new ExactValues());
        Assert.Contains(operation, rule.Operations);
        return Run(rule, entry, 1, I(0, before), I(1, operation, target));
    }
}
