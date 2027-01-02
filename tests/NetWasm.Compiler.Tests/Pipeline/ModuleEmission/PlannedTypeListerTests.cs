// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

public sealed class PlannedTypeListerTests
{
    private static readonly AssemblyIdentity Library = new("PlannedTypeListerTests.Library");
    private static readonly CliTypeIdentity Byte = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
    private static readonly CliTypeIdentity Color = CliTypeIdentity.Named(Library, "Library", "Color", isValueType: true);
    private static readonly CliTypeIdentity Point = CliTypeIdentity.Named(Library, "Library", "Point", isValueType: true);
    private static readonly CliTypeIdentity Box = CliTypeIdentity.Named(Library, "Library", "Box`1", isValueType: false);

    // The two identities of an enum are equal, so a set keeps the first; the list is the same whichever it kept.
    [Fact]
    public void AnEnumIsListedWithItsUnderlyingTypeWhereverItStands()
    {
        AssertSettled(static color => color);
        AssertSettled(static color => CliTypeIdentity.GenericInstantiation(Box, [Point, color]));
        AssertSettled(static color => CliTypeIdentity.SzArray(color));
        AssertSettled(static color => CliTypeIdentity.Array(color, 2));
        AssertSettled(static color => CliTypeIdentity.SzArray(CliTypeIdentity.GenericInstantiation(Box, [CliTypeIdentity.SzArray(color)])));

        static void AssertSettled(Func<CliTypeIdentity, CliTypeIdentity> named)
        {
            var written = named(Color.WithStackStorageType(Byte));
            Assert.Equal(Text(written), Text(Assert.Single(List(named(Color)))));
            Assert.Equal(Text(written), Text(Assert.Single(List(written))));
        }
    }

    [Fact]
    public void OtherTypesStayAsTheyAre()
    {
        var text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
        var points = CliTypeIdentity.GenericInstantiation(Box, [Point]);

        Assert.All(List(text, points, Point), static type => Assert.Null(type.StackStorageType));
    }

    [Fact]
    public void TheTypesAreInTheOrderOfTheirNames()
    {
        var names = List(Point, Box, Color).Select(static type => type.CanonicalName).ToArray();

        Assert.Equal(names.Order(StringComparer.Ordinal), names);
        Assert.Equal(3, names.Length);
    }

    [Fact]
    public void BothArgumentsAreNeeded()
    {
        Assert.Throws<ArgumentNullException>("types", () => new PlannedTypeLister().List(null!, new Definitions()));
        Assert.Throws<ArgumentNullException>("definitions", () => new PlannedTypeLister().List([], null!));
    }

    private static ImmutableArray<CliTypeIdentity> List(params CliTypeIdentity[] types) => new PlannedTypeLister().List(types, new Definitions());

    // What the plans write of a type: its parts and each one's underlying type.
    private static string Text(CliTypeIdentity type) =>
        $"{type.CanonicalName}:{type.StackKind}:{type.StackStorageType}({string.Join(",", type.Components.Select(Text))})";

    private sealed class Definitions : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity type) => type.Equals(Color)
            ? new(new(Library, 0x02000002), "Library", "Color", true, [], []) { IsEnum = true, EnumUnderlyingType = Byte }
            : new(new(Library, 0x02000003), "Library", "Point", true, [], []);
    }
}
