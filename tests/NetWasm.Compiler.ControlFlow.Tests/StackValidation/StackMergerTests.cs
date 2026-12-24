// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// The stack of a join.
public sealed class StackMergerTests
{
    [Theory]
    [InlineData("I4 F8", "I4 F8", "I4 F8")]
    [InlineData("", "", "")]
    [InlineData("I4 NativeInt", "I4 ManagedAddress", "I4 ManagedAddress")]
    [InlineData("ManagedAddress", "NativeInt", "ManagedAddress")]
    [InlineData("NativeInt", "I4", null)]
    [InlineData("I4", "NativeInt", null)]
    [InlineData("I4", "I4 I4", null)]
    public void OnlyANativeIntAndAManagedPointerMeet(string existing, string incoming, string? merged) =>
        Assert.Equal(merged, new StackMerger().Merge(Kinds(existing), Kinds(incoming)) is { } stack ? string.Join(" ", stack) : null);
}
