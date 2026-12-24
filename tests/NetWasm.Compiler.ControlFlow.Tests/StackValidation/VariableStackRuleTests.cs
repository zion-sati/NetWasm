// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Arguments and locals.
public sealed class VariableStackRuleTests
{
    // Locals of int64 and float32; the static method's argument is an int32.
    [Theory]
    [InlineData(CilOperation.LoadLocal, 1, "I4", "I4 F4")]
    [InlineData(CilOperation.StoreLocal, 0, "I4 I8", "I4")]
    [InlineData(CilOperation.StoreLocal, 0, "F4", "invalid: F4 does not coerce to I8")]
    [InlineData(CilOperation.LoadLocal, 2, "", "invalid: invalid local index 2")]
    [InlineData(CilOperation.LoadLocal, -1, "", "invalid: invalid local index -1")]
    [InlineData(CilOperation.LoadArgument, 0, "", "I4")]
    [InlineData(CilOperation.StoreArgument, 0, "I4", "")]
    [InlineData(CilOperation.StoreArgument, 0, "I8", "invalid: I8 does not coerce to I4")]
    [InlineData(CilOperation.LoadArgument, 1, "", "invalid: invalid argument index 1")]
    public void LoadsAndStoresTheVariablesKind(CilOperation operation, int index, string entry, string left) =>
        Assert.Equal(left, Load(Body(CliValueKind.Void, 8, [CliValueKind.I8, CliValueKind.F4], I(0, operation, new CilOperand.Index(index))), entry));

    [Theory]
    [InlineData(false, 0, "ManagedReference")]
    [InlineData(true, 0, "ManagedAddress")]
    [InlineData(false, 1, "I4")]
    [InlineData(false, 2, "invalid: invalid argument index 1")]
    public void AnInstanceMethodsFirstArgumentIsItsReceiver(bool valueType, int index, string left)
    {
        var body = Body(CliValueKind.Void, 8, [], I(0, CilOperation.LoadArgument, new CilOperand.Index(index)));

        Assert.Equal(left, Load(body with { Method = body.Method with { IsStatic = false, DeclaringType = valueType ? ValueTypeKey : TypeKey } }, ""));
    }

    [Fact]
    public void AnInstancesSignatureTypesItsArguments()
    {
        var body = Body(CliValueKind.Void, 8, [], I(0, CilOperation.LoadArgument, new CilOperand.Index(0)));
        var instance = new MethodInstanceModel(body.Method, Long, [], MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.F8));

        Assert.Equal("F8", Load(body with { MethodInstance = instance }, ""));
    }

    private static string Load(CilMethodBody body, string entry)
    {
        var rule = new VariableStackRule(new FakeProgram(), new ExactStores());
        Assert.Contains(body.Instructions[0].Operation, rule.Operations);
        return Run(rule.Apply, entry, body);
    }
}
