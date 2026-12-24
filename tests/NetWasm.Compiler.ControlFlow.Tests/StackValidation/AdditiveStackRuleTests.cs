// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Sums and differences: of addresses here, of numbers by the actors (F4 for numbers, I8 for integers).
public sealed class AdditiveStackRuleTests
{
    [Theory]
    [InlineData(CilOperation.Add, "I4 ManagedAddress I4", "I4 ManagedAddress")]
    [InlineData(CilOperation.Add, "NativeInt ManagedAddress", "ManagedAddress")]
    [InlineData(CilOperation.Add, "ManagedAddress I8", "F4")]
    [InlineData(CilOperation.Add, "I8 ManagedAddress", "F4")]
    [InlineData(CilOperation.Add, "ManagedAddress ManagedAddress", "F4")]
    [InlineData(CilOperation.Add, "I4 I4", "F4")]
    [InlineData(CilOperation.AddCheckedUnsigned, "ManagedAddress NativeInt", "ManagedAddress")]
    [InlineData(CilOperation.AddCheckedUnsigned, "I4 ManagedAddress", "ManagedAddress")]
    [InlineData(CilOperation.AddCheckedUnsigned, "I4 I4", "I8")]
    [InlineData(CilOperation.Subtract, "ManagedAddress I4", "ManagedAddress")]
    [InlineData(CilOperation.Subtract, "ManagedAddress ManagedAddress", "NativeInt")]
    [InlineData(CilOperation.Subtract, "I4 ManagedAddress", "F4")]
    [InlineData(CilOperation.Subtract, "ManagedAddress I8", "F4")]
    [InlineData(CilOperation.Subtract, "I4 I4", "F4")]
    [InlineData(CilOperation.SubtractCheckedUnsigned, "ManagedAddress NativeInt", "ManagedAddress")]
    [InlineData(CilOperation.SubtractCheckedUnsigned, "ManagedAddress ManagedAddress", "NativeInt")]
    [InlineData(CilOperation.SubtractCheckedUnsigned, "I4 I4", "I8")]
    public void AddressesTakeOffsetsAndDifferences(CilOperation operation, string entry, string left) =>
        Assert.Equal(left, Run(new AdditiveStackRule(new AnyNumbers(), new AnyIntegers()), operation, entry));
}
