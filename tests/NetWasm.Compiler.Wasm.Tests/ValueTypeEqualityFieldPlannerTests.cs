// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class ValueTypeEqualityFieldPlannerTests
{
    private static readonly AssemblyIdentity Assembly = new("PlannerTests");
    private static readonly CliTypeIdentity I4 =
        CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    [Fact]
    public void PlansNestedValueAndReferenceLeavesWithoutPadding()
    {
        var nested = Type("Nested");
        var text = CliTypeIdentity.Named(
            Assembly,
            "Tests",
            "Text",
            isValueType: false);
        var nestedField = Field(1, "Value", I4);
        var numberField = Field(2, "Number", I4);
        var valueField = Field(3, "Nested", nested);
        var textField = Field(4, "Text", text);
        var fixture = new Fixture(
            [Definition("Nested", [nestedField]),
             Definition("Root", [numberField, valueField, textField])],
            [nestedField, numberField, valueField, textField],
            [(nestedField.Key, 0), (numberField.Key, 0),
             (valueField.Key, 4), (textField.Key, 8)]);

        var result = fixture.Planner.Plan(Type("Root"), StructComparison.Equality);

        Assert.Equal(
            [new ValueTypeEqualityField(0, I4),
             new ValueTypeEqualityField(4, I4),
             new ValueTypeEqualityField(8, text)],
            result.ToArray());
    }

    [Fact]
    public void SubstitutesConstructedGenericAndExpandsInlineArray()
    {
        var parameter = CliTypeIdentity.GenericParameter(method: false, 0);
        var genericDefinition = Type("Container`1");
        var genericField = Field(5, "Value", parameter);
        var inlineField = Field(6, "Element", I4);
        var holderField = Field(11, "Elements", Type("Inline"));
        var fixture = new Fixture(
            [Definition("Container`1", [genericField]),
             Definition("Inline", [inlineField]) with { InlineArrayLength = 3 },
             Definition("Holder", [holderField])],
            [genericField, inlineField, holderField],
            [(genericField.Key, 0), (inlineField.Key, 0), (holderField.Key, 0)]);

        var constructed = CliTypeIdentity.GenericInstantiation(
            genericDefinition,
            [I4]);

        Assert.Equal(
            [new ValueTypeEqualityField(0, I4)],
            fixture.Planner.Plan(constructed, StructComparison.HashCode).ToArray());
        Assert.Equal(
            [new ValueTypeEqualityField(0, I4),
             new ValueTypeEqualityField(4, I4),
             new ValueTypeEqualityField(8, I4)],
            fixture.Planner.Plan(Type("Holder"), StructComparison.HashCode).ToArray());
    }

    [Fact]
    public void EmptyValueHasNoLeavesAndRecursiveValueIsRejected()
    {
        var recursive = Type("Recursive");
        var recursiveField = Field(7, "Self", recursive);
        var fixture = new Fixture(
            [Definition("Empty", []), Definition("Recursive", [recursiveField])],
            [recursiveField],
            [(recursiveField.Key, 0)]);

        Assert.Empty(fixture.Planner.Plan(Type("Empty"), StructComparison.Equality));
        Assert.Throws<InvalidOperationException>(() =>
            fixture.Planner.Plan(recursive, StructComparison.Equality));
    }

    [Fact]
    public void TreatsManagedAddressesAndPointersAsAtomicLeaves()
    {
        var fixture = new Fixture([], [], []);
        var managedAddress = CliTypeIdentity.ManagedByReference(I4);
        var pointer = CliTypeIdentity.UnmanagedPointer(I4);

        Assert.Equal(
            [new ValueTypeEqualityField(0, managedAddress)],
            fixture.Planner.Plan(managedAddress, StructComparison.Equality).ToArray());
        Assert.Equal(
            [new ValueTypeEqualityField(0, pointer)],
            fixture.Planner.Plan(pointer, StructComparison.Equality).ToArray());
    }

    // A field whose type overrides Equals is one entry, where it lies, with the method that asks it.
    [Fact]
    public void AFieldWithItsOwnEqualsHasTheMethodThatAsksIt()
    {
        var own = Type("Owning");
        var inner = Field(8, "Inner", I4);
        var first = Field(9, "First", I4);
        var second = Field(10, "Second", own);
        var fixture = new Fixture(
            [Definition("Owning", [inner]) with { Methods = [EqualsObject.Key] }, Definition("Holder", [first, second])],
            [inner, first, second],
            [(inner.Key, 0), (first.Key, 0), (second.Key, 4)]);

        Assert.Equal(
            [new ValueTypeEqualityField(0, I4), new ValueTypeEqualityField(4, own) { Method = FixedMethod.Asking }],
            fixture.Planner.Plan(Type("Holder"), StructComparison.Equality).ToArray());
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        var fixture = new Fixture([], [], []);
        var comparisons = new StructComparisonPlanner(fixture, fixture, fixture, new NullableTypeResolver());
        Assert.Throws<ArgumentNullException>(() => new ValueTypeEqualityFieldPlanner(null!, new FixedMethod(), fixture, fixture));
        Assert.Throws<ArgumentNullException>(() => new ValueTypeEqualityFieldPlanner(comparisons, null!, fixture, fixture));
        Assert.Throws<ArgumentNullException>(() => new ValueTypeEqualityFieldPlanner(comparisons, new FixedMethod(), null!, fixture));
        Assert.Throws<ArgumentNullException>(() => new ValueTypeEqualityFieldPlanner(comparisons, new FixedMethod(), fixture, null!));
    }

    private static readonly MethodDefinitionModel EqualsObject = new(new(Assembly, 900), new(Assembly, 901), "Equals", false,
        MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference), 0)
    { IsVirtual = true };

    private sealed class FixedMethod : IStructFieldMethodResolver
    {
        public static MethodInstanceModel Asking { get; } = new(EqualsObject, I4, [], EqualsObject.Signature);

        public MethodInstanceModel Resolve(ComparedStructField field, StructComparison comparison) => Asking;
    }

    private static CliTypeIdentity Type(string name) =>
        CliTypeIdentity.Named(Assembly, "Tests", name, isValueType: true);

    private static EntityKey Key(int token) => new(Assembly, token);

    private static FieldDefinitionModel Field(
        int token,
        string name,
        CliTypeIdentity type) => new(
        Key(token),
        Key(100 + token),
        name,
        type,
        isStatic: false);

    private static TypeDefinitionModel Definition(
        string name,
        ImmutableArray<FieldDefinitionModel> fields) => new(
        Key(200 + name.Length),
        "Tests",
        name,
        IsValueType: true,
        [.. fields.Select(field => field.Key)],
        []);

    private sealed class Fixture :
        ITypeDefinitionResolver,
        IFieldRepository,
        IMethodRepository,
        IInstanceFieldLayoutProvider,
        IValueLayoutProvider
    {
        private readonly Dictionary<string, TypeDefinitionModel> _types;
        private readonly Dictionary<EntityKey, FieldDefinitionModel> _fields;
        private readonly Dictionary<EntityKey, int> _offsets;

        public Fixture(
            IEnumerable<TypeDefinitionModel> types,
            IEnumerable<FieldDefinitionModel> fields,
            IEnumerable<(EntityKey Field, int Offset)> offsets)
        {
            _types = types.ToDictionary(type => type.FullName);
            _fields = fields.ToDictionary(field => field.Key);
            _offsets = offsets.ToDictionary(pair => pair.Field, pair => pair.Offset);
            var nullables = new NullableTypeResolver();
            Planner = new ValueTypeEqualityFieldPlanner(new StructComparisonPlanner(this, this, this, nullables),
                new FixedMethod(), this, this);
        }

        public ValueTypeEqualityFieldPlanner Planner { get; }

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            _types[identity.FullName!];

        public MethodDefinitionModel GetMethod(EntityKey key) => EqualsObject;

        public FieldDefinitionModel GetField(EntityKey key) => _fields[key];

        public FieldLayout GetFieldLayout(FieldInstanceModel field) =>
            new(_offsets[field.Definition.Key]);

        public FieldLayout GetFieldLayout(EntityKey field) =>
            new(_offsets[field]);

        public ValueLayout GetValueLayout(CliTypeIdentity type) => new(
            type,
            type.StackKind is CliValueKind.I8 or CliValueKind.F8 ? 8 : 4,
            4,
            []);
    }
}
