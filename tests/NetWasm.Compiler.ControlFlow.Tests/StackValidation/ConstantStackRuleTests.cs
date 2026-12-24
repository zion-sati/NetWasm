// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Instructions that only push.
public sealed class ConstantStackRuleTests
{
    [Theory]
    [InlineData(CilOperation.LoadInt32, "F4", "F4 I4")]
    [InlineData(CilOperation.LoadTypeToken, "", "I4")]
    [InlineData(CilOperation.SizeOf, "", "I4")]
    [InlineData(CilOperation.LoadInt64, "", "I8")]
    [InlineData(CilOperation.LoadFloat32, "", "F4")]
    [InlineData(CilOperation.LoadFloat64, "", "F8")]
    [InlineData(CilOperation.LoadVector128, "", "V128")]
    [InlineData(CilOperation.LoadNull, "", "ManagedReference")]
    [InlineData(CilOperation.LoadString, "", "ManagedReference")]
    [InlineData(CilOperation.LoadArgumentAddress, "", "ManagedAddress")]
    [InlineData(CilOperation.LoadLocalAddress, "", "ManagedAddress")]
    [InlineData(CilOperation.LoadStaticFieldAddress, "", "ManagedAddress")]
    [InlineData(CilOperation.LoadFunction, "", "NativeInt")]
    [InlineData(CilOperation.GetTypeFacts, "", "NativeInt")]
    public void PushesAKindOfItsOwn(CilOperation operation, string entry, string left) =>
        Assert.Equal(left, Run(new ConstantStackRule(), operation, entry));
}
