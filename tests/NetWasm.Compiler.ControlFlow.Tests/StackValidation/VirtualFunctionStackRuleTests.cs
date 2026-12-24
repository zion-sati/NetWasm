// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// The address of a virtual method.
public sealed class VirtualFunctionStackRuleTests
{
    private readonly FakeProgram _program = new();

    [Fact]
    public void TakesAnObjectAndOnlyAVirtualInstanceMethod()
    {
        const string Invalid = "invalid: ldvirtftn requires a virtual instance method";
        var staticVirtual = _program.GetMethod(InstanceCallKey) with { IsStatic = true };

        Assert.Equal("F4 NativeInt", Load(new CilOperand.Entity(InstanceCallKey), "F4 ManagedReference"));
        Assert.Equal("invalid: I4 is not ManagedReference", Load(new CilOperand.Entity(InstanceCallKey), "I4"));
        Assert.Equal(Invalid, Load(new CilOperand.Entity(NonVirtualCallKey), "ManagedReference"));
        Assert.Equal(Invalid, Load(new CilOperand.MethodInstance(new(staticVirtual, Long, [], staticVirtual.Signature)), "ManagedReference"));
    }

    private string Load(CilOperand method, string entry) =>
        Run(new VirtualFunctionStackRule(new MethodTargetReader(_program), new ExactValues()), CilOperation.LoadVirtualFunction, entry, method);
}
