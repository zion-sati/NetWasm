// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Arrays, here of int64.
public sealed class ArrayStackRuleTests
{
    [Theory]
    [InlineData(CilOperation.NewArray, "F4 I4", "F4 ManagedReference")]
    [InlineData(CilOperation.NewArray, "NativeInt", "ManagedReference")]
    [InlineData(CilOperation.NewArray, "I8", "invalid: array length must be int32 or native integer")]
    [InlineData(CilOperation.LoadArrayLength, "ManagedReference", "I4")]
    [InlineData(CilOperation.LoadArrayElementReference, "ManagedReference I4", "ManagedReference")]
    [InlineData(CilOperation.LoadArrayElementReference, "ManagedReference F4", "invalid: array index must be int32 or native integer")]
    [InlineData(CilOperation.LoadArrayElement, "ManagedReference NativeInt", "I8")]
    [InlineData(CilOperation.LoadArrayElement, "I4 I4", "invalid: I4 is not ManagedReference")]
    [InlineData(CilOperation.LoadArrayElementAddress, "ManagedReference I4", "ManagedAddress")]
    [InlineData(CilOperation.StoreArrayElementReference, "ManagedReference I4 ManagedReference", "")]
    [InlineData(CilOperation.StoreArrayElementReference, "ManagedReference I4 I4", "invalid: I4 is not ManagedReference")]
    [InlineData(CilOperation.StoreArrayElement, "F4 ManagedReference I4 I8", "F4")]
    [InlineData(CilOperation.StoreArrayElement, "ManagedReference I4 I4", "invalid: I4 is not I8")]
    public void TakesTheIndexAboveTheArray(CilOperation operation, string entry, string left) =>
        Assert.Equal(left, Run(new ArrayStackRule(new CoercedValuePopper(new ExactValues())), operation, entry, LongType));

    [Theory]
    [InlineData(CliValueKind.F4, "ManagedReference I4 F8", "; 2 F8 to F4")]
    [InlineData(CliValueKind.I4, "ManagedReference I4 NativeInt", "; 2 NativeInt to I4")]
    public void AnElementTakesAValueThatCoerces(CliValueKind element, string entry, string left) =>
        Assert.Equal(left, Run(
            new ArrayStackRule(new CoercedValuePopper(new ExactValues())), CilOperation.StoreArrayElement, entry,
            new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(element))));
}
