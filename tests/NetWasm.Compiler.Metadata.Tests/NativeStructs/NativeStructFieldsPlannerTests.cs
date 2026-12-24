// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;
using static NetWasm.Compiler.Metadata.Tests.NativeStructs.NativeFieldFixtures;

namespace NetWasm.Compiler.Metadata.Tests.NativeStructs;

public sealed class NativeStructFieldsPlannerTests
{
    private static readonly TypeDefinitionModel Sequential = Definition(CliTypeLayoutKind.Sequential);
    private readonly Queue<PlannedNativeField?> _planned = [];
    private NativeStructLayout? _inherited = Layout(0, 1);

    private static TypeDefinitionModel Definition(CliTypeLayoutKind layout, int pack = 0, int size = 0) =>
        new(new(NativeStructSource.Assembly, 0x02000001), "Native", "Point", true, [], []) { LayoutKind = layout, PackingSize = pack, DeclaredSize = size };

    private static PlannedNativeField Item(int size, int alignment, NativeScalarForm? form = null, NativeStructLayout? nested = null, NativeReference? reference = null) =>
        new(new(Field(I4), I4, 0, size, form, nested) { Reference = reference }, alignment);

    private NativeStructLayout? Plan(TypeDefinitionModel definition, FieldDefinitionModel[] fields, params PlannedNativeField?[] planned) =>
        Plan(Struct("Point"), definition, fields, true, planned);

    private NativeStructLayout? Plan(CliTypeIdentity type, TypeDefinitionModel definition, FieldDefinitionModel[] fields, bool structure,
        params PlannedNativeField?[] planned)
    {
        foreach (var item in planned) _planned.Enqueue(item);
        return new NativeStructFieldsPlanner(new Bases(_inherited), new Kinds(_planned), new Scalars())
            .Plan(type, definition, [.. fields], Pass(structure: structure), new FixedTypePlanner(null));
    }

    [Theory]
    [InlineData(0, 0, 4, 12, 16, 4)]
    [InlineData(2, 0, 2, 10, 12, 2)]
    [InlineData(0, 30, 4, 12, 32, 4)]
    public void FieldsAreAlignedUpToThePack(int pack, int declared, int second, int third, int size, int alignment)
    {
        var layout = Plan(Definition(CliTypeLayoutKind.Sequential, pack, declared), [Field(I4), Field(I4), Field(I4)],
            Item(1, 1), Item(8, 4), Item(2, 2))!;

        Assert.Equal([0, second, third], layout.Fields.Select(field => field.Offset));
        Assert.Equal((size, alignment, false), (layout.Size, layout.Alignment, layout.Converts));
        Assert.Equal(Utf16, layout.Scalar);
    }

    // An inherited layout moves an explicit offset, and a class passes as no scalar.
    [Fact]
    public void ExplicitFieldsStartAfterTheInheritedOnes()
    {
        _inherited = Layout(8, 8, false, new NativeStructField(Field(I4), I4, 0, 8, null, null));

        var layout = Plan(Class("Derived"), Definition(CliTypeLayoutKind.Explicit), [Field(I4, offset: 4), Field(I4, offset: 0)], true, Item(4, 4), Item(2, 2))!;

        Assert.Equal([0, 12, 8], layout.Fields.Select(field => field.Offset));
        Assert.Equal((16, 8, true, false, null), (layout.Size, layout.Alignment, layout.Converts, layout.CopiesWhole, layout.Scalar));
    }

    [Fact]
    public void AStructThatConvertsButKeepsItsBytesIsCopiedWhole()
    {
        var kept = NativeScalarMarshalling.Form(Utf16, null, System.Reflection.MethodImportAttributes.CharSetUnicode)!;
        var changed = NativeScalarMarshalling.Form(Bool, null, default)!;
        (bool, bool) Copies(PlannedNativeField item) => Plan(Sequential, [Field(I4)], item) is { } layout ? (layout.Converts, layout.CopiesWhole) : default;

        Assert.Equal((false, false), Copies(Item(4, 4)));
        Assert.Equal((true, true), Copies(Item(2, 2, kept)));
        Assert.Equal((true, false), Copies(Item(4, 4, changed)));
        Assert.Equal((true, true), Copies(Item(4, 4, nested: Layout(4, 4, true) with { CopiesWhole = true })));
        Assert.Equal((true, false), Copies(Item(4, 4, nested: Layout(4, 4, true))));
        Assert.Equal((true, false), Copies(Item(4, 4, reference: new(NativeReferenceKind.Delegate))));
    }

    [Fact]
    public void AFieldWithoutANativeFormOrAnOffsetHasNoLayout()
    {
        Assert.Null(Plan(Sequential, [Field(I4)], [null]));
        Assert.Null(Plan(Definition(CliTypeLayoutKind.Explicit), [Field(I4)], Item(4, 4)));
        _inherited = null;
        Assert.Null(Plan(Sequential, [Field(I4)], Item(4, 4)));
    }

    // A [MarshalAs] beyond a native type counts only as an inline field of a structure.
    [Theory]
    [InlineData(true, 3, true)]
    [InlineData(true, null, false)]
    [InlineData(false, 3, false)]
    public void AComplexMarshalAsIsOnlyAStructuresInlineField(bool structure, int? count, bool planned) =>
        Assert.Equal(planned, Plan(Struct("Point"), Sequential, [Field(I4, count: count, complex: true)], structure, Item(4, 4)) is not null);

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        var planner = new NativeStructFieldsPlanner(new Bases(null), new Kinds([]), new Scalars());
        var types = new FixedTypePlanner(null);
        Assert.Throws<ArgumentNullException>("type", () => planner.Plan(null!, Sequential, [], Pass(), types));
        Assert.Throws<ArgumentNullException>("definition", () => planner.Plan(I4, null!, [], Pass(), types));
        Assert.Throws<ArgumentNullException>("pass", () => planner.Plan(I4, Sequential, [], null!, types));
        Assert.Throws<ArgumentNullException>("types", () => planner.Plan(I4, Sequential, [], Pass(), null!));
    }

    private sealed class Bases(NativeStructLayout? layout) : INativeBaseLayoutPlanner
    {
        public NativeStructLayout? Plan(CliTypeIdentity type, NativeStructPass pass, INativeStructTypePlanner types) => layout;
    }

    private sealed class Kinds(Queue<PlannedNativeField?> planned) : INativeFieldPlanner
    {
        public PlannedNativeField? Plan(NativeFieldDeclaration field, NativeStructPass pass, INativeStructTypePlanner types) => planned.Dequeue();
    }

    private sealed class Scalars : ISingleNativeScalarFinder
    {
        public CliTypeIdentity? Find(NativeStructLayout layout) => Utf16;
    }
}
