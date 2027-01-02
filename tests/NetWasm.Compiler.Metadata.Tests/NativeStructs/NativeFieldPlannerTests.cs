// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;
using static NetWasm.Compiler.Metadata.Tests.NativeStructs.NativeFieldFixtures;

namespace NetWasm.Compiler.Metadata.Tests.NativeStructs;

public sealed class NativeFieldPlannerTests
{
    private readonly NativeStructSource _structs = new();
    private readonly FixedFieldPlanner _references = new(new PlannedNativeField(new(Field(Text), Text, 0, 4, null, null), 4));

    private readonly FixedFieldPlanner _stubReferences = new(null);

    private NativeFieldPlanner Planner() => new(_structs, _references, _stubReferences);

    private PlannedNativeField? Plan(CliTypeIdentity type, UnmanagedType? marshalAs = null, bool unicode = false, bool structure = true,
        NativeStructLayout? nested = null) =>
        Planner().Plan(Declared(type, marshalAs, unicode), Pass(8, structure), new FixedTypePlanner(nested));

    [Theory]
    [InlineData("bool", null, false, "primitive:i4", 4)]
    [InlineData("bool", UnmanagedType.U1, false, "primitive:u1", 1)]
    [InlineData("char", null, true, "primitive:u2", 2)]
    [InlineData("char", null, false, "primitive:u1", 1)]
    [InlineData("bool", UnmanagedType.LPStr, false, null, 0)]
    public void ABoolOrCharIsItsNativeScalar(string name, UnmanagedType? marshalAs, bool unicode, string? native, int size)
    {
        var planned = Plan(CliTypeIdentity.Primitive(name, CliValueKind.I4), marshalAs, unicode);

        Assert.Equal((native, size, size), (planned?.Field.Conversion!.Native.CanonicalName, planned?.Field.Size ?? 0, planned?.Alignment ?? 0));
    }

    [Fact]
    public void APrimitiveOrAPointerKeepsItsType()
    {
        Assert.Equal((4, 4), (Plan(I4)!.Value.Field.Size, Plan(I4, UnmanagedType.I4)!.Value.Alignment));
        Assert.Null(Plan(I4, UnmanagedType.LPStr));
        Assert.Null(Plan(CliTypeIdentity.Primitive("typedreference", CliValueKind.ValueType)));
        Assert.Equal((8, 8), (Plan(CliTypeIdentity.UnmanagedPointer(I4))!.Value.Field.Size,
            Plan(CliTypeIdentity.FunctionPointer(new(0, 0, 0, new(I4, []))))!.Value.Alignment));
    }

    [Fact]
    public void AStructuresReferenceAndAStubsGoToTheirOwnPlanners()
    {
        Assert.NotNull(Plan(Text));
        Assert.Null(Plan(Text, structure: false));
        Assert.Null(Plan(Class("Thing"), structure: false));
        Assert.Equal(Text, Assert.Single(_references.Asked).Type);
        Assert.Equal([Text, Class("Thing")], _stubReferences.Asked.Select(field => field.Type));
    }

    [Theory]
    [InlineData("i2", 2)]
    [InlineData("string", 0)]
    public void AnEnumIsItsUnderlyingType(string underlying, int size)
    {
        var shade = _structs.Add("Shade", []);
        _structs.Change(shade, definition => definition with { IsEnum = true, EnumUnderlyingType = CliTypeIdentity.Primitive(underlying, CliValueKind.I4) });

        var planned = Plan(shade);
        Assert.Equal(size, planned?.Field.Size ?? 0);
        // The enum's own name doesn't say what it is stored as; the field a stub's body names does.
        Assert.Null(shade.StackStorageType);
        Assert.Equal(size == 0 ? null : $"{shade.CanonicalName} primitive:{underlying} I4",
            planned is { Field.Type: var type } ? $"{type.CanonicalName} {type.StackStorageType?.CanonicalName} {type.StackKind}" : null);
    }

    [Fact]
    public void ANestedStructIsCopiedByItsFieldsOnlyWhenItConverts()
    {
        var point = _structs.Add("Point", []);
        var converts = Layout(12, 4, converts: true);

        Assert.Same(converts, Plan(point, nested: converts)!.Value.Field.Nested);
        Assert.Equal((12, 4, null), Plan(point, nested: Layout(12, 4)) is { } copied ? (copied.Field.Size, copied.Alignment, copied.Field.Nested) : default);
        Assert.Null(Plan(point));
        Assert.Null(Plan(Struct("Unknown"), nested: converts));
        Assert.Null(Plan(CliTypeIdentity.GenericInstantiation(point, [I4]), nested: converts));
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        var types = new FixedTypePlanner(null);
        Assert.Throws<ArgumentNullException>("field", () => Planner().Plan(null!, Pass(), types));
        Assert.Throws<ArgumentNullException>("pass", () => Planner().Plan(Declared(I4), null!, types));
        Assert.Throws<ArgumentNullException>("types", () => Planner().Plan(Declared(I4), Pass(), null!));
    }
}
