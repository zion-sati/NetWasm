// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Stacks;

public sealed class StackTypeJoinerTests
{
    private static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    private static readonly CliTypeIdentity Color = CliTypeIdentity.Named(Assembly, "", "Color", true, CliValueKind.I4);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    public static TheoryData<CliTypeIdentity?, CliTypeIdentity?, CliTypeIdentity?> Slots => new()
    {
        { Struct("Point"), Struct("Point"), Struct("Point") }, { null, null, null }, { null, Object, null }, { Object, null, null },
        { Class("Item"), Class("Other"), Object }, { Bool, Integer, Integer }, { Color, Bool, Integer },
        { Class("Item"), Integer, null }, { Integer, Class("Item"), null }, { Struct("Point"), Struct("Size"), null },
        { Integer, CliTypeIdentity.FromStackKind(CliValueKind.I8), null },
        { CliTypeIdentity.ManagedByReference(Integer), CliTypeIdentity.ManagedByReference(Bool), null },
    };

    [Theory]
    [MemberData(nameof(Slots))]
    public void ASlotTakesWhatBothPathsPush(CliTypeIdentity? left, CliTypeIdentity? right, CliTypeIdentity? joined) =>
        Assert.Equal(joined, new StackTypeJoiner().Join(left, right));
}
