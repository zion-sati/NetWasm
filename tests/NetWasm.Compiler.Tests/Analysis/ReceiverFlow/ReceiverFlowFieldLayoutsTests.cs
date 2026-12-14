// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// The reference fields a type's objects or values hold, as the flow's field nodes: a class's own and its base types'
// instance fields, through its struct fields; a type's statics on their own; a generic type's fields per
// instantiation, of their substituted types; nothing for an interface, a primitive or an array.
public sealed class ReceiverFlowFieldLayoutsTests
{
    private static readonly AssemblyIdentity Assembly = new("Layouts");
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

    [Fact]
    public void AClassHoldsItsOwnItsBasesAndItsStructsReferenceFields()
    {
        var types = new Types();
        var operation = types.Interface("IOperation");
        var pair = types.Struct("Pair", [("First", operation, false), ("Count", Int32, false)]);
        types.Struct("Empty", []);
        var root = types.Class("Root", [("Name", Object, false)]);
        var holder = types.Class("Holder", [("A", operation, false), ("P", pair, false), ("Shared", operation, true),
            ("Count", Int32, false)], root);
        var layouts = Layouts(types);
        var bases = new ReceiverFlowBaseTypes(types, types);

        Assert.Equal(["Holder.A", "Pair.First", "Root.Name"], Names(types, layouts.ReferenceFields(holder)));
        Assert.Equal(["Holder.Shared"], Names(types, layouts.ReferenceFields(holder, statics: true)));
        Assert.Equal([root], bases.BaseTypes(holder));
        Assert.Equal(bases.BaseTypes(holder), bases.BaseTypes(holder));
        Assert.Equal(layouts.ReferenceFields(holder), layouts.ReferenceFields(holder));
        Assert.Empty(layouts.ReferenceFields(operation));
        Assert.Empty(layouts.ReferenceFields(Int32));
        Assert.Empty(layouts.ReferenceFields(CliTypeIdentity.SzArray(operation)));
        Assert.Empty(bases.BaseTypes(Int32));
    }

    // A struct with a static field of its own type lists its fields once; a modified field type is its element's.
    [Fact]
    public void AStructsStaticOfItsOwnTypeAndModifiedFieldTypesAreFollowed()
    {
        var types = new Types();
        var self = CliTypeIdentity.Named(Assembly, "Layouts", "Self", true);
        types.Struct("Self", [("Empty", self, true), ("Next", Object, false)]);
        var volatileObject = CliTypeIdentity.Modified(Object, CliTypeIdentity.Named(Assembly, "System.Runtime.CompilerServices",
            "IsVolatile", false), isRequired: true);
        var holder = types.Class("Holder", [("Value", volatileObject, false)]);
        var layouts = Layouts(types);

        Assert.Equal(["Self.Next"], Names(types, layouts.ReferenceFields(self, statics: false)));
        Assert.Equal(["Self.Next"], Names(types, layouts.ReferenceFields(self, statics: true)));
        Assert.Equal(["Holder.Value"], Names(types, layouts.ReferenceFields(holder)));
    }

    [Fact]
    public void AGenericTypesFieldsArePerInstantiationOfTheirSubstitutedTypes()
    {
        var types = new Types();
        var definition = CliTypeIdentity.Named(Assembly, "Layouts", "Box`1", false);
        var box = CliTypeIdentity.GenericInstantiation(definition, [Object]);
        var numbers = CliTypeIdentity.GenericInstantiation(definition, [Int32]);
        types.Generic("Box`1", definition, [box, numbers], [("Value", CliTypeIdentity.GenericParameter(false, 0), false)]);
        var layouts = Layouts(types);

        var field = Assert.Single(layouts.ReferenceFields(box));
        Assert.Equal(Object, field.Type);
        Assert.EndsWith("|" + box.CanonicalName, field.Node.Owner);
        Assert.Empty(layouts.ReferenceFields(numbers));
        Assert.Empty(layouts.ReferenceFields(definition));
    }

    // A type reaches object memory when its objects or values hold any instance field, its own or a base's, whatever
    // the field's type; an array and a generic parameter (which may be either) do too. An interface, a primitive, a
    // class with only statics and a fieldless base reach none.
    [Fact]
    public void AnInlineArraysElementIsItsOneInstanceField()
    {
        var types = new Types();
        var items = types.Struct("Items", [("Empty", Object, true), ("Item", Object, false)], inlineArrayLength: 4);
        var plain = types.Struct("Plain", [("Item", Object, false)]);
        var pair = types.Struct("Pair", [("First", Object, false), ("Second", Object, false)], inlineArrayLength: 2);
        var holder = types.Class("Holder", [("Item", Object, false)]);
        var definition = CliTypeIdentity.Named(Assembly, "Layouts", "Buffer`1", true);
        var strings = CliTypeIdentity.GenericInstantiation(definition, [String]);
        types.Generic("Buffer`1", definition, [strings], [("Item", CliTypeIdentity.GenericParameter(false, 0), false)],
            inlineArrayLength: 2);
        var volatileItems = CliTypeIdentity.Modified(items, CliTypeIdentity.Named(Assembly,
            "System.Runtime.CompilerServices", "IsVolatile", false), isRequired: true);
        var arrays = new ReceiverFlowInlineArrays(types, types);

        Assert.Equal("Items.Item", types.Name(arrays.ElementField(volatileItems, Object)!.Value));
        var element = arrays.ElementField(strings, String)!.Value;
        Assert.Equal("Buffer.Item", types.Name(element));
        Assert.EndsWith("|" + strings.CanonicalName, element.Owner);
        Assert.Null(arrays.ElementField(items, String));
        Assert.Null(arrays.ElementField(strings, Object));
        Assert.Null(arrays.ElementField(plain, Object));
        Assert.Null(arrays.ElementField(pair, Object));
        Assert.Null(arrays.ElementField(holder, Object));
        Assert.Null(arrays.ElementField(Int32, Object));
        Assert.Null(arrays.ElementField(CliTypeIdentity.GenericInstantiation(definition, [CliTypeIdentity.GenericParameter(true, 0)]),
            Object));
        Assert.Throws<ArgumentNullException>("array", () => arrays.ElementField(null!, Object));
        Assert.Throws<ArgumentNullException>("element", () => arrays.ElementField(items, null!));
        Assert.Throws<ArgumentNullException>("typeDefinitions", () => new ReceiverFlowInlineArrays(null!, types));
        Assert.Throws<ArgumentNullException>("fields", () => new ReceiverFlowInlineArrays(types, null!));
    }

    [Fact]
    public void ArgumentsAreRequired()
    {
        var types = new Types();
        var bases = new ReceiverFlowBaseTypes(types, types);
        Assert.Throws<ArgumentNullException>("typeDefinitions", () => new ReceiverFlowFieldLayouts(null!, types, bases));
        Assert.Throws<ArgumentNullException>("fields", () => new ReceiverFlowFieldLayouts(types, null!, bases));
        Assert.Throws<ArgumentNullException>("baseTypes", () => new ReceiverFlowFieldLayouts(types, types, null!));
        Assert.Throws<ArgumentNullException>("typeDefinitions", () => new ReceiverFlowBaseTypes(null!, types));
        Assert.Throws<ArgumentNullException>("baseTypes", () => new ReceiverFlowBaseTypes(types, null!));
        Assert.Throws<ArgumentNullException>("type", () => Layouts(types).ReferenceFields(null!));
        Assert.Throws<ArgumentNullException>("type", () => bases.BaseTypes(null!));
    }

    private static ReceiverFlowFieldLayouts Layouts(Types types) =>
        new(types, types, new ReceiverFlowBaseTypes(types, types));

    private static string[] Names(Types types, ImmutableArray<(FlowNodeKey Node, CliTypeIdentity Type)> fields) =>
        [.. fields.Select(field => types.Name(field.Node)).Order(StringComparer.Ordinal)];

    private sealed class Types : ITypeDefinitionResolver, IFieldRepository, IBaseTypeResolver
    {
        private readonly Dictionary<CliTypeIdentity, TypeDefinitionModel> _definitions = [];
        private readonly Dictionary<EntityKey, FieldDefinitionModel> _fields = [];
        private readonly Dictionary<CliTypeIdentity, CliTypeIdentity> _bases = [];
        private readonly Dictionary<string, string> _names = new(StringComparer.Ordinal);
        private int _token = 0x02000001;
        private int _field = 0x04000001;

        public CliTypeIdentity Class(string name, (string Name, CliTypeIdentity Type, bool IsStatic)[] fields,
            CliTypeIdentity? baseType = null)
        {
            var type = CliTypeIdentity.Named(Assembly, "Layouts", name, false);
            Add(name, type, false, fields);
            if (baseType is not null) _bases[type] = baseType;
            return type;
        }

        public CliTypeIdentity Struct(string name, (string Name, CliTypeIdentity Type, bool IsStatic)[] fields,
            int inlineArrayLength = 0)
        {
            var type = CliTypeIdentity.Named(Assembly, "Layouts", name, true);
            Add(name, type, true, fields, inlineArrayLength);
            return type;
        }

        public CliTypeIdentity Interface(string name)
        {
            var type = CliTypeIdentity.Named(Assembly, "Layouts", name, false);
            _definitions[type] = new TypeDefinitionModel(new(Assembly, _token++), "Layouts", name, false, [], []) { IsInterface = true };
            return type;
        }

        public void Generic(string name, CliTypeIdentity definition, CliTypeIdentity[] instantiations,
            (string Name, CliTypeIdentity Type, bool IsStatic)[] fields, int inlineArrayLength = 0)
        {
            var model = Add(name, definition, definition.IsValueType, fields, inlineArrayLength);
            foreach (var instantiation in instantiations) _definitions[instantiation] = model;
        }

        public string Name(FlowNodeKey node) => _names[node.Owner.Split('|')[0]];

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => _definitions[identity];

        public FieldDefinitionModel GetField(EntityKey key) => _fields[key];

        public CliTypeIdentity? Resolve(CliTypeIdentity type) => _bases.GetValueOrDefault(type);

        private TypeDefinitionModel Add(string name, CliTypeIdentity type, bool valueType,
            (string Name, CliTypeIdentity Type, bool IsStatic)[] fields, int inlineArrayLength = 0)
        {
            var key = new EntityKey(Assembly, _token++);
            var keys = new List<EntityKey>();
            foreach (var field in fields)
            {
                var fieldKey = new EntityKey(Assembly, _field++);
                _fields[fieldKey] = new FieldDefinitionModel(fieldKey, key, field.Name, field.Type, field.IsStatic);
                _names[fieldKey.ToString()] = $"{name.Split('`')[0]}.{field.Name}";
                keys.Add(fieldKey);
            }
            var model = new TypeDefinitionModel(key, "Layouts", name, valueType, [.. keys], [])
            {
                InlineArrayLength = inlineArrayLength,
            };
            _definitions[type] = model;
            return model;
        }
    }
}
