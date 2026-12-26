// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Units;

// A last compile's methods asked for a field by its instance or by its definition; an edited one may ask the other way.
public sealed class ReplayFieldLayoutProviderTests
{
    private static readonly CliTypeIdentity Unit = CliTypeIdentity.Named(App, "", "Unit", false);
    private static readonly FieldInstanceModel Field = new(
        new(new(App, 0x04000001), new(App, 0x02000001), "Value", CliValueKind.I4, false), Unit, Unit);
    private static readonly string Definition = UnitQueryKeys.Of(Field.Definition.Key);

    [Fact]
    public void AnInstanceFieldHasTheLayoutKeptOfItOrOfItsDefinition()
    {
        var (own, defined) = (new FieldLayout(8), new FieldLayout(12));

        Assert.Equal(own, new ReplayInstanceFieldLayoutProvider(Last((UnitQueryKind.InstanceField, Field.CanonicalName, own),
            (UnitQueryKind.InstanceFieldOfDefinition, Definition, defined))).GetFieldLayout(Field));
        Assert.Equal(defined, new ReplayInstanceFieldLayoutProvider(Last((UnitQueryKind.InstanceFieldOfDefinition, Definition, defined))).GetFieldLayout(Field));
    }

    [Fact]
    public void AStaticFieldHasTheLayoutKeptOfItOrOfItsDefinition()
    {
        var (own, defined) = (new StaticFieldLayout(80), new StaticFieldLayout(120));

        Assert.Equal(own, new ReplayStaticFieldLayoutProvider(Last((UnitQueryKind.StaticField, Field.CanonicalName, own),
            (UnitQueryKind.StaticFieldOfDefinition, Definition, defined))).GetStaticFieldLayout(Field));
        Assert.Equal(defined, new ReplayStaticFieldLayoutProvider(Last((UnitQueryKind.StaticFieldOfDefinition, Definition, defined))).GetStaticFieldLayout(Field));
    }
}
