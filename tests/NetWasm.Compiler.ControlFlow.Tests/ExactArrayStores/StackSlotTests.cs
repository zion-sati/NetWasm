// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.ExactArrayStores;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores.ExactArrayFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores;

// Where two paths meet, a slot is what both say of it: null fits any type, and an array both have is exact when both are.
public sealed class StackSlotTests
{
    private static readonly StackSlot Strings = new(Of(StringType), IsExactArray: true);
    private static readonly StackSlot Text = new(StringType);

    public static TheoryData<StackSlot, StackSlot, StackSlot> Meetings => new()
    {
        { Strings, Strings, Strings },
        { Strings, new(Of(StringType)), new(Of(StringType)) },
        { Strings, new(Of(ObjectType), IsExactArray: true), default },
        { Text, new(ObjectType), default },
        { Text, default, default },
        { default, default, default },
        { StackSlot.Null, Text, Text },
        { StackSlot.Null, Strings, Strings },
        { StackSlot.Null, default, default },
        { StackSlot.Null, StackSlot.Null, StackSlot.Null },
    };

    [Theory]
    [MemberData(nameof(Meetings))]
    public void ASlotIsWhatBothPathsSay(StackSlot first, StackSlot second, StackSlot met)
    {
        Assert.Equal(met, first.Meet(second));
        Assert.Equal(met, second.Meet(first));
    }

    [Fact]
    public void OnlyNullIsNull()
    {
        Assert.True(StackSlot.Null.IsNull);
        Assert.False(default(StackSlot).IsNull);
        Assert.False(Text.IsNull);
    }
}
