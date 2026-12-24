// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Fields, here of int32.
public sealed class FieldStackRuleTests
{
    private readonly FieldStackRule _rule = new(new FakeProgram(), new ExactStores());

    [Theory]
    [InlineData(CilOperation.LoadField, "F4 ManagedReference", "F4 I4")]
    [InlineData(CilOperation.LoadField, "ManagedAddress", "I4")]
    [InlineData(CilOperation.LoadField, "NativeInt", "I4")]
    [InlineData(CilOperation.LoadField, "ValueType", "I4")]
    [InlineData(CilOperation.LoadField, "V128", "I4")]
    [InlineData(CilOperation.LoadField, "I4", "invalid: expected managed receiver but found I4")]
    [InlineData(CilOperation.LoadFieldAddress, "ManagedReference", "ManagedAddress")]
    [InlineData(CilOperation.LoadFieldAddress, "F8", "invalid: expected managed receiver but found F8")]
    [InlineData(CilOperation.StoreField, "ManagedReference I4", "")]
    [InlineData(CilOperation.StoreField, "ManagedReference I8", "invalid: I8 does not coerce to I4")]
    [InlineData(CilOperation.StoreField, "F4 I4", "invalid: expected managed receiver but found F4")]
    [InlineData(CilOperation.LoadStaticField, "", "I4")]
    [InlineData(CilOperation.StoreStaticField, "I4", "")]
    [InlineData(CilOperation.StoreStaticField, "F4", "invalid: F4 does not coerce to I4")]
    public void ReadsAndWritesTheFieldsKind(CilOperation operation, string entry, string left) =>
        Assert.Equal(left, Run(_rule, operation, entry, new CilOperand.Entity(InstanceFieldKey)));

    [Fact]
    public void AnInstancesFieldHasItsTypeAndAnInstructionWithoutAFieldFails()
    {
        var field = new FieldInstanceModel(new FakeProgram().GetField(StaticFieldKey), Long, Long);

        Assert.Equal("I8", Run(_rule, CilOperation.LoadStaticField, "", new CilOperand.FieldInstance(field)));
        Assert.Throws<InvalidOperationException>(() => Run(_rule, CilOperation.LoadStaticField, ""));
    }
}
