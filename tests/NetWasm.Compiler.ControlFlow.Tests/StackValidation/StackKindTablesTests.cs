// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// The tables over the kinds of stack values.
public sealed class StackKindTablesTests
{
    [Fact]
    public void EachSetHoldsItsKinds()
    {
        Assert.Equal("I4 I8 NativeInt", Held(StackKinds.Integer));
        Assert.Equal("I4 I8 F4 F8 NativeInt", Held(StackKinds.Numeric));
        Assert.Equal("F4 F8", Held(StackKinds.Floating));
        Assert.Equal("I4 NativeInt", Held(StackKinds.AddressOffset));
        Assert.Equal("ManagedReference ValueType ManagedAddress V128",
            Held(StackKinds.ManagedReference | StackKinds.ValueType | StackKinds.ManagedAddress | StackKinds.V128));
    }

    [Fact]
    public void NumbersCombineWithTheirOwnKindAndItsWiderOne()
    {
        var kinds = Kinds(Held(StackKinds.Numeric));
        var combined =
            from left in kinds
            from right in kinds
            let kind = StackKindTables.Combine(left, right)
            where kind is not null
            select $"{left}+{right}={kind}";

        Assert.Equal(
        [
            "I4+I4=I4", "I4+NativeInt=NativeInt", "I8+I8=I8", "F4+F4=F4", "F4+F8=F8", "F8+F4=F8", "F8+F8=F8",
            "NativeInt+I4=NativeInt", "NativeInt+NativeInt=NativeInt",
        ], combined);
    }

    private static string Held(StackKinds kinds) => string.Join(" ", Enum.GetValues<CliValueKind>().Where(kind => kinds.Holds(kind)));
}
