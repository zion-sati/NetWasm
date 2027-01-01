// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Boxing, unboxing and casts, here of an int64.
public sealed class ObjectStackRuleTests
{
    [Theory]
    [InlineData(CilOperation.Box, "F4 I8", "F4 ManagedReference")]
    [InlineData(CilOperation.Box, "I4", "invalid: I4 is not I8")]
    [InlineData(CilOperation.Unbox, "ManagedReference", "ManagedAddress")]
    [InlineData(CilOperation.UnboxAny, "ManagedReference", "I8")]
    [InlineData(CilOperation.CastClass, "ManagedReference", "ManagedReference")]
    [InlineData(CilOperation.IsInstance, "ManagedReference", "ManagedReference")]
    [InlineData(CilOperation.IsInstance, "I4", "invalid: I4 is not ManagedReference")]
    public void TakesAnObjectOrTheValueItBoxes(CilOperation operation, string entry, string left) =>
        Assert.Equal(left, Run(new ObjectStackRule(new CoercedValuePopper(new ExactValues())), operation, entry, LongType));

    [Fact]
    public void ABoxTakesAValueThatCoerces() =>
        Assert.Equal("ManagedReference; 0 F8 to F4", Run(
            new ObjectStackRule(new CoercedValuePopper(new ExactValues())), CilOperation.Box, "F8",
            new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.F4))));
}
