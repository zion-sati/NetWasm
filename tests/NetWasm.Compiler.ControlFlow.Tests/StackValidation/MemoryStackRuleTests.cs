// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Memory at an address, here of an int64.
public sealed class MemoryStackRuleTests
{
    [Theory]
    [InlineData(CilOperation.LoadObject, "F4 ManagedAddress", "F4 I8")]
    [InlineData(CilOperation.LoadObject, "NativeInt", "I8")]
    [InlineData(CilOperation.LoadObject, "I4", "invalid: operation requires an address operand")]
    [InlineData(CilOperation.StoreObject, "ManagedAddress I8", "")]
    [InlineData(CilOperation.StoreObject, "ManagedAddress I4", "invalid: I4 is not I8")]
    [InlineData(CilOperation.StoreObject, "I4 I8", "invalid: operation requires an address operand")]
    [InlineData(CilOperation.CopyObject, "ManagedAddress NativeInt", "")]
    [InlineData(CilOperation.CopyObject, "I4 NativeInt", "invalid: operation requires an address operand")]
    [InlineData(CilOperation.CopyObject, "NativeInt I4", "invalid: operation requires an address operand")]
    [InlineData(CilOperation.InitializeObject, "NativeInt", "")]
    [InlineData(CilOperation.InitializeObject, "I4", "invalid: operation requires an address operand")]
    [InlineData(CilOperation.LocalAllocate, "I4", "NativeInt")]
    [InlineData(CilOperation.LocalAllocate, "NativeInt", "NativeInt")]
    [InlineData(CilOperation.LocalAllocate, "I8", "invalid: localloc requires an int32 or native-integer size")]
    [InlineData(CilOperation.CopyBlock, "NativeInt NativeInt I4", "")]
    [InlineData(CilOperation.CopyBlock, "NativeInt NativeInt I8", "invalid: block size must be int32 or native integer")]
    [InlineData(CilOperation.CopyBlock, "NativeInt I4 I4", "invalid: operation requires an address operand")]
    [InlineData(CilOperation.CopyBlock, "I4 NativeInt I4", "invalid: operation requires an address operand")]
    [InlineData(CilOperation.InitializeBlock, "ManagedAddress I4 NativeInt", "")]
    [InlineData(CilOperation.InitializeBlock, "ManagedAddress I4 F4", "invalid: block size must be int32 or native integer")]
    [InlineData(CilOperation.InitializeBlock, "ManagedAddress I8 I4", "invalid: I8 is not I4")]
    [InlineData(CilOperation.InitializeBlock, "I4 I4 I4", "invalid: operation requires an address operand")]
    [InlineData(CilOperation.CompareExchange, "ManagedAddress I8 I8", "I8")]
    [InlineData(CilOperation.CompareExchange, "ManagedAddress I8 I4", "invalid: I4 is not I8")]
    [InlineData(CilOperation.CompareExchange, "ManagedAddress I4 I8", "invalid: I4 is not I8")]
    [InlineData(CilOperation.CompareExchange, "NativeInt I8 I8", "invalid: NativeInt is not ManagedAddress")]
    public void TakesAddressesAndValues(CilOperation operation, string entry, string left) =>
        Assert.Equal(left, Run(new MemoryStackRule(new ExactValues(), new CoercedValuePopper(new ExactValues())), operation, entry, LongType));

    [Theory]
    [InlineData(CilOperation.StoreObject, "ManagedAddress F8", "; 1 F8 to F4")]
    [InlineData(CilOperation.CompareExchange, "ManagedAddress F4 F8", "invalid: F8 is not F4")]
    public void AStoreTakesAValueThatCoerces(CilOperation operation, string entry, string left) =>
        Assert.Equal(left, Run(
            new MemoryStackRule(new ExactValues(), new CoercedValuePopper(new ExactValues())), operation, entry,
            new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.F4))));
}
