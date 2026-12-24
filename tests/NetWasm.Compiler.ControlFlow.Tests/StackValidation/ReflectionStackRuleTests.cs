// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Member tokens and reflection objects.
public sealed class ReflectionStackRuleTests
{
    [Fact]
    public void AMemberTokenNamesItsMember()
    {
        var program = new FakeProgram();
        var method = program.GetMethod(StaticCallKey);
        var field = program.GetField(StaticFieldKey);

        Assert.Equal("NativeInt", Reflect(CilOperation.LoadMethodToken, "", new CilOperand.MethodInstance(new(method, Long, [], method.Signature))));
        Assert.Equal("NativeInt", Reflect(CilOperation.LoadFieldToken, "", new CilOperand.FieldInstance(new(field, Long, Long))));
        Assert.Equal("invalid: method token has no method operand", Reflect(CilOperation.LoadMethodToken, ""));
        Assert.Equal("invalid: field token has no field operand", Reflect(CilOperation.LoadFieldToken, ""));
    }

    [Theory]
    [InlineData(CilOperation.MaterializeMethod, 1, "I4 NativeInt", "I4 ManagedReference")]
    [InlineData(CilOperation.MaterializeField, 2, "F4 NativeInt I4", "F4 ManagedReference")]
    [InlineData(CilOperation.MaterializeField, 2, "NativeInt NativeInt", "invalid: NativeInt is not I4")]
    [InlineData(CilOperation.MaterializeMethod, 1, "I4", "invalid: I4 is not NativeInt")]
    [InlineData(CilOperation.MaterializeMethod, 0, "", "invalid: member materialization arity is invalid")]
    [InlineData(CilOperation.MaterializeMethod, 3, "", "invalid: member materialization arity is invalid")]
    public void AMemberIsMadeOfItsHandles(CilOperation operation, int handles, string entry, string left) =>
        Assert.Equal(left, Reflect(operation, entry, new CilOperand.Index(handles)));

    [Fact]
    public void TypesAreMadeOfTokensAndObjects()
    {
        Assert.Equal("ManagedReference", Reflect(CilOperation.MaterializeType, "I4"));
        Assert.Equal("ManagedReference", Reflect(CilOperation.GetObjectType, "ManagedReference"));
        Assert.Equal("ManagedReference", Reflect(CilOperation.GetObjectType, "ManagedAddress", LongType));
        Assert.Equal("invalid: ManagedReference is not ManagedAddress", Reflect(CilOperation.GetObjectType, "ManagedReference", LongType));
        Assert.Equal("invalid: member materialization has no arity operand", Reflect(CilOperation.MaterializeField, "NativeInt"));
    }

    private static string Reflect(CilOperation operation, string entry, CilOperand? operand = null) =>
        Run(new ReflectionStackRule(new ExactValues()), operation, entry, operand);
}
