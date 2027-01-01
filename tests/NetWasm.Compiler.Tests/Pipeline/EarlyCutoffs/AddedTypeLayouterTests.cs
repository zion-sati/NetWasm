// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AddedTypeLayouterTests
{
    private const string Source = """
        public class First { public int Number; public string Text; public static int Shared; public class Inner { public First Outer; } }
        public struct Pair { public string Text; public long Size; }
        public class Holder { public byte Small; public Pair Pair; public object Last; }
        public class Derived : First { public int More; }
        public class Box<T> { public byte Small; public T Value; }
        public class Full : Box<Pair> { public int More; }
        public interface IPlain { }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, 4)]
    [InlineData(WasmTarget.Wasm64, 8)]
    public void ObjectsLieAsInAFullCompile(WasmTarget target, int reference)
    {
        using var program = new LoadedFields(Source);

        var layouts = Layout(program, target, "First", "Inner", "Pair", "Holder");

        Assert.Equal([90, 91, 92, 93], layouts.Types.Select(static type => type.Layout.TypeId.Value));
        Assert.Equal([90, 91, 92, 93], layouts.Types.Select(static type => type.Layout.LastSubtypeId.Value));
        Assert.Equal([3, 3, 4, 3], layouts.Types.Select(static type => type.BaseTypeId));
        var (first, inner, pair, holder) = (layouts.Types[0], layouts.Types[1], layouts.Types[2], layouts.Types[3]);
        var fields = layouts.Fields.ToDictionary(field => program.Services.Fields.GetField(field.Field).Name + field.Field.MetadataToken, static field => field.Layout.Offset);
        int At(string type, string name) => fields[name + program.Fields.Single(field =>
            field.Name == name && program.Services.Types.GetTypeDefinition(field.DeclaringType).Name.EndsWith(type, StringComparison.Ordinal)).Key.MetadataToken];
        Assert.Equal([At("First", "Text")], first.Layout.ReferenceOffsets);
        Assert.Equal([At("Inner", "Outer")], inner.Layout.ReferenceOffsets);
        Assert.Equal([At("Holder", "Pair"), At("Holder", "Last")], holder.Layout.ReferenceOffsets);
        Assert.Equal([0], pair.Value!.ReferenceOffsets);
        Assert.Equal([pair.Value.BoxedPayloadOffset], pair.Layout.ReferenceOffsets);
        Assert.Equal(16, pair.Value.Size);
        Assert.Equal((null, null, null), (first.Value, inner.Value, holder.Value));
        Assert.Equal((null, first.Identity), (first.DeclaringType, inner.DeclaringType));
        Assert.DoesNotContain(layouts.Fields, field => program.Services.Fields.GetField(field.Field).IsStatic);
        Assert.Contains(layouts.Values, value => value.Type.Equals(pair.Identity));
        Assert.True(first.Layout.Size >= At("First", "Text") + reference);
    }

    // Its own fields, which another instantiation has elsewhere; a class may derive from it, now or in a later edit.
    [Fact]
    public void AnInstantiationLiesAsInAFullCompile()
    {
        using var program = new LoadedFields(Source);
        var box = CliTypeIdentity.GenericInstantiation(Identity(program, "Box`1"), [Identity(program, "Pair")]);

        Assert.True(Lay(program, WasmTarget.Wasm32, [], [box, Identity(program, "Full"), Identity(program, "IPlain")]).Holds(out var layouts, out var obstacle), obstacle);

        var (boxed, full, plain) = (layouts.Types[0], layouts.Types[1], layouts.Types[2]);
        Assert.Equal((3, 90, 0), (boxed.BaseTypeId, full.BaseTypeId, plain.BaseTypeId));
        var value = layouts.InstantiatedFields.Single(static field => field.Field.EndsWith("Value", StringComparison.Ordinal) || field.Layout.Offset > 8).Layout.Offset;
        Assert.Equal([value], boxed.Layout.ReferenceOffsets);
        Assert.Equal([value], full.Layout.ReferenceOffsets);
        Assert.True(full.Layout.Size > boxed.Layout.Size);

        Assert.True(Lay(program, WasmTarget.Wasm32, [(UnitQueryKind.ObjectLayout, box.CanonicalName, boxed.Layout with { TypeId = new(ProgramNumberKind.Type, 40) })], [Identity(program, "Full")]).Holds(out var later, out obstacle), obstacle);
        Assert.Equal(40, Assert.Single(later!.Types).BaseTypeId);
        Assert.Equal((full.Layout.Size, value), (later!.Types[0].Layout.Size, later.Types[0].Layout.ReferenceOffsets.Single()));
        Assert.False(Lay(program, WasmTarget.Wasm32, [], [Identity(program, "Full")]).Holds(out _, out obstacle));
        Assert.Equal($"the program does not have {box}, the base of an added type", obstacle);
    }

    // An array is an object of System.Array, whichever its element, and says nothing of how the element lies.
    [Fact]
    public void AnArrayIsDescribedBySystemArray()
    {
        using var program = new LoadedFields(Source);
        var array = program.Metadata.Types.Single(static type => type.FullName == "System.Array");
        var pair = Identity(program, "Pair");
        CliTypeIdentity[] types = [CliTypeIdentity.SzArray(pair), CliTypeIdentity.Array(pair, 2), CliTypeIdentity.SzArray(CliTypeIdentity.SzArray(pair))];

        Assert.True(Lay(program, WasmTarget.Wasm32, [(UnitQueryKind.ObjectLayoutOfDefinition, UnitQueryKeys.Of(array.Key), new ObjectLayout(7, 8, []))], types).Holds(out var layouts, out var obstacle), obstacle);

        Assert.Equal(types, layouts.Types.Select(static type => type.Identity));
        Assert.All(layouts.Types, type => Assert.Equal((array.Key, 7, null, null), (type.Definition.Key, type.BaseTypeId, type.DeclaringType, type.Value)));
        Assert.Equal([90, 91, 92], layouts.Types.Select(static type => type.Layout.TypeId.Value));
        Assert.False(Lay(program, WasmTarget.Wasm32, [], types).Holds(out _, out obstacle));
        Assert.EndsWith(", the base of an added type", obstacle, StringComparison.Ordinal);
    }

    [Fact]
    public void AValueTheProgramHasIsNotGivenAgain()
    {
        using var program = new LoadedFields(Source);
        var pair = Identity(program, "Pair");

        Assert.DoesNotContain(Layout(program, WasmTarget.Wasm32, [(UnitQueryKind.ValueLayout, pair.CanonicalName, new ValueLayout(pair, 16, 8, [0]))], "Holder").Values,
            value => value.Type.Equals(pair));
    }

    // Code that compares a struct reads the fields of one in it, which it need not name.
    [Fact]
    public void TheFieldsOfAStructInAnAddedTypeAreGivenOnce()
    {
        using var program = new LoadedFields(Source);
        var (text, small) = (program.Fields.Single(field => field.Name == "Text" && field.DeclaringType == Type(program, "Pair")).Key, program.Fields.Single(field => field.Name == "Small" && field.DeclaringType == Type(program, "Holder")).Key);
        (UnitQueryKind Kind, string Key, object Answer) Had(EntityKey field) => (UnitQueryKind.InstanceFieldOfDefinition, UnitQueryKeys.Of(field), new FieldLayout(0));

        Assert.Contains(Layout(program, WasmTarget.Wasm32, "Holder").Fields, field => field.Field == text);
        var fields = Layout(program, WasmTarget.Wasm32, [Had(text), Had(small)], "Holder").Fields;
        Assert.DoesNotContain(fields, field => field.Field == text);
        // One of the added type itself may have been another in an edit before.
        Assert.Contains(fields, field => field.Field == small);
    }

    [Fact]
    public void ABaseTypeTheProgramLacksIsAnObstacle()
    {
        using var program = new LoadedFields(Source);
        var first = Identity(program, "First");

        Assert.False(Lay(program, WasmTarget.Wasm32, [], "Derived").Holds(out _, out var obstacle));

        Assert.Equal($"the program does not have {first}, the base of an added type", obstacle);
    }

    // The builder gives a number to any type it lays out on the way, and nothing would tell the program of that one.
    [Fact]
    public void AnotherTypeThatTheLayoutNumbersIsAnObstacle()
    {
        using var program = new LoadedFields(Source);
        var real = program.Service<IManagedObjectLayoutBuilderFactory>();
        var numbering = EmissionFixtures.Fake<IManagedObjectLayoutBuilderFactory>((create, given) =>
        {
            given.OfType<ManagedTypeLayoutBuildState>().Single().NextTypeId++;
            return create.Invoke(real, given);
        });
        var layouter = new AddedTypeLayouter(program.Service<IValueLayoutResolverFactory>(), numbering, program.Service<ITypeFinderFactory>(),
            program.Service<ITypeIdentityResolverFactory>(), program.Service<IMetadataEntityBaseTypeResolverFactory>(), program.Service<IMetadataIdentityBaseTypeResolverFactory>(),
            program.Service<ILayoutBaseTypeResolverFactory>());

        Assert.False(layouter.Layout([Identity(program, "First")], 90, WasmTarget.Wasm32, Last(program, []), program.Metadata, program.Services).Holds(out _, out var obstacle));

        Assert.Equal("an added type needs another the program does not have", obstacle);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        using var program = new LoadedFields(Source);
        var (values, objects, finders) = (program.Service<IValueLayoutResolverFactory>(), program.Service<IManagedObjectLayoutBuilderFactory>(), program.Service<ITypeFinderFactory>());
        var (identities, entities, bases) = (program.Service<ITypeIdentityResolverFactory>(), program.Service<IMetadataEntityBaseTypeResolverFactory>(),
            program.Service<IMetadataIdentityBaseTypeResolverFactory>());
        var layoutBases = program.Service<ILayoutBaseTypeResolverFactory>();
        var layouter = new AddedTypeLayouter(values, objects, finders, identities, entities, bases, layoutBases);
        var last = EditedMethodFixtures.Last();

        Assert.Throws<ArgumentNullException>("values", () => new AddedTypeLayouter(null!, objects, finders, identities, entities, bases, layoutBases));
        Assert.Throws<ArgumentNullException>("objects", () => new AddedTypeLayouter(values, null!, finders, identities, entities, bases, layoutBases));
        Assert.Throws<ArgumentNullException>("finders", () => new AddedTypeLayouter(values, objects, null!, identities, entities, bases, layoutBases));
        Assert.Throws<ArgumentNullException>("identities", () => new AddedTypeLayouter(values, objects, finders, null!, entities, bases, layoutBases));
        Assert.Throws<ArgumentNullException>("entityBases", () => new AddedTypeLayouter(values, objects, finders, identities, null!, bases, layoutBases));
        Assert.Throws<ArgumentNullException>("identityBases", () => new AddedTypeLayouter(values, objects, finders, identities, entities, null!, layoutBases));
        Assert.Throws<ArgumentNullException>("layoutBases", () => new AddedTypeLayouter(values, objects, finders, identities, entities, bases, null!));
        Assert.Throws<ArgumentNullException>("snapshot", () => layoutBases.Create(null!));
        Assert.Throws<ArgumentNullException>("finders", () => new LayoutBaseTypeResolverFactory(null!, identities, bases));
        Assert.Throws<ArgumentNullException>("identities", () => new LayoutBaseTypeResolverFactory(finders, null!, bases));
        Assert.Throws<ArgumentNullException>("baseTypes", () => new LayoutBaseTypeResolverFactory(finders, identities, null!));
        Assert.Throws<ArgumentNullException>("last", () => layouter.Layout([], 9, WasmTarget.Wasm32, null!, program.Metadata, program.Services));
        Assert.Throws<ArgumentNullException>("snapshot", () => layouter.Layout([], 9, WasmTarget.Wasm32, last, null!, program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => layouter.Layout([], 9, WasmTarget.Wasm32, last, program.Metadata, null!));
    }

    private static AddedTypeLayouts Layout(LoadedFields program, WasmTarget target, params string[] types) => Layout(program, target, [], types);

    private static AddedTypeLayouts Layout(LoadedFields program, WasmTarget target, (UnitQueryKind Kind, string Key, object Answer)[] had, params string[] types)
    {
        Assert.True(Lay(program, target, had, types).Holds(out var layouts, out var obstacle), obstacle);
        return layouts;
    }

    private static CutoffFinding<AddedTypeLayouts> Lay(LoadedFields program, WasmTarget target, (UnitQueryKind Kind, string Key, object Answer)[] had, params string[] types) =>
        Lay(program, target, had, [.. types.Select(type => Identity(program, type))]);

    private static CutoffFinding<AddedTypeLayouts> Lay(LoadedFields program, WasmTarget target, (UnitQueryKind Kind, string Key, object Answer)[] had, CliTypeIdentity[] types) =>
        program.Service<IAddedTypeLayouter>().Layout([.. types], 90, target, Last(program, had), program.Metadata, program.Services);

    // The program has object as type 3 and System.ValueType as type 4.
    private static UnitAnswers Last(LoadedFields program, (UnitQueryKind Kind, string Key, object Answer)[] had)
    {
        (UnitQueryKind, string, object) Has(string name, int id) => (UnitQueryKind.ObjectLayoutOfDefinition,
            UnitQueryKeys.Of(program.Metadata.Types.Single(type => type.FullName == name && type.Key.Assembly.Name != "App").Key), new ObjectLayout(id, 8, []));
        return EditedMethodFixtures.Last([Has("System.Object", 3), Has("System.ValueType", 4), .. had]);
    }

    private static CliTypeIdentity Identity(LoadedFields program, string name) => program.Service<ITypeIdentityResolverFactory>().Create(program.Metadata).GetTypeIdentity(Type(program, name));

    private static EntityKey Type(LoadedFields program, string name) => program.Metadata.Types.Single(type =>
        type.Key.Assembly.Name == "App" && (type.Name == name || type.Name.EndsWith("+" + name, StringComparison.Ordinal))).Key;
}
