// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Arrays of two dimensions, here of int64.
public sealed class RectangularArrayStackRuleTests
{
    [Theory]
    [InlineData(CilOperation.NewRectangularArray, "F4 I4 I4", "F4 ManagedReference")]
    [InlineData(CilOperation.NewBoundedRectangularArray, "F4 I4 I4 I4 I4", "F4 ManagedReference")]
    [InlineData(CilOperation.NewRectangularArray, "I4 I8", "invalid: I8 is not I4")]
    [InlineData(CilOperation.LoadRectangularArrayElement, "F4 ManagedReference I4 I4", "F4 I8")]
    [InlineData(CilOperation.LoadRectangularArrayElementAddress, "ManagedReference I4 I4", "ManagedAddress")]
    [InlineData(CilOperation.LoadRectangularArrayElementAddress, "I4 I4 I4", "invalid: I4 is not ManagedReference")]
    [InlineData(CilOperation.StoreRectangularArrayElement, "F4 ManagedReference I4 I4 I8", "F4")]
    [InlineData(CilOperation.StoreRectangularArrayElement, "ManagedReference I4 I4 I4", "invalid: I4 is not I8")]
    public void TakesAnIndexPerDimension(CilOperation operation, string entry, string left) =>
        Assert.Equal(left, Run(new RectangularArrayStackRule(new ExactValues()), operation, entry, new CilOperand.TypeIdentity(CliTypeIdentity.Array(Long, 2))));
}
