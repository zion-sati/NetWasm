// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Conversions.
public sealed class ConversionStackRuleTests
{
    [Theory]
    [InlineData(CilOperation.ConvertInt32, "F4 F8", "F4 I4")]
    [InlineData(CilOperation.ConvertInt32Unsigned, "I8", "I4")]
    [InlineData(CilOperation.ConvertInt32, "ManagedAddress", "invalid: operation requires a numeric operand")]
    [InlineData(CilOperation.ConvertInt64, "ManagedAddress", "I8")]
    [InlineData(CilOperation.ConvertInt64Unsigned, "I4", "I8")]
    [InlineData(CilOperation.ConvertInt64, "ManagedReference", "invalid: conversion to int64 requires a numeric or managed-address operand")]
    [InlineData(CilOperation.ConvertNativeInt, "ManagedReference", "NativeInt")]
    [InlineData(CilOperation.ConvertNativeUInt, "ManagedAddress", "NativeInt")]
    [InlineData(CilOperation.ConvertNativeInt, "F4", "NativeInt")]
    [InlineData(CilOperation.ConvertNativeInt, "ValueType", "invalid: operation requires a numeric, managed-address or object operand")]
    [InlineData(CilOperation.ConvertFloat32, "I4", "F4")]
    [InlineData(CilOperation.ConvertFloat32, "V128", "invalid: operation requires a numeric operand")]
    [InlineData(CilOperation.ConvertFloat64, "I4", "F8")]
    [InlineData(CilOperation.ConvertFloat64, "V128", "invalid: operation requires a numeric operand")]
    [InlineData(CilOperation.ConvertFloatUnsigned, "F4 I4", "F4 F8")]
    [InlineData(CilOperation.CheckFinite, "F4", "F4")]
    [InlineData(CilOperation.CheckFinite, "F8", "F8")]
    [InlineData(CilOperation.CheckFinite, "I4", "invalid: ckfinite requires a floating value")]
    [InlineData(CilOperation.ConvertNumeric, "ManagedAddress", "invalid: operation requires a numeric operand")]
    [InlineData(CilOperation.ConvertNumeric, "I4", "invalid: numeric conversion metadata is missing")]
    public void TakesWhatConvertsAndLeavesItsResult(CilOperation operation, string entry, string left) =>
        Assert.Equal(left, Run(new ConversionStackRule(new AnyInteger()), operation, entry));

    [Theory]
    [InlineData(8, false, "I4")]
    [InlineData(32, false, "I4")]
    [InlineData(64, false, "I8")]
    [InlineData(32, true, "NativeInt")]
    public void ANumericConversionLeavesItsWidth(int width, bool native, string left) =>
        Assert.Equal(left, Run(new ConversionStackRule(new AnyInteger()), CilOperation.ConvertNumeric, "F8",
            new CilOperand.NumericConversion(width, false, false, false, native)));
}
