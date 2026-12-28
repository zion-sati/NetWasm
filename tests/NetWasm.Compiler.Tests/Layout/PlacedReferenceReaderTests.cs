// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Layout;

// The reference fields an explicit layout gives one address: the type's own, and those of the structs it embeds, at the
// target's offsets.
public sealed class PlacedReferenceReaderTests
{
    private static readonly AssemblyIdentity Assembly = new("Placed");
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    [Fact]
    public void FieldsOfOneAddressAreOneGroupWhicheverStructsTheyAreIn()
    {
        var types = new Types();
        var wide = types.Struct("Wide", [("Any", Object), ("Count", Int32)]);
        var narrow = types.Struct("Narrow", [("Text", String)]);
        var both = types.Explicit("Both", isValueType: true,
            [("Own", Object, 0), ("Wide", wide, 0), ("Narrow", narrow, 0), ("Again", narrow, 0), ("Alone", Object, 32), ("Number", Int32, 40)]);

        Assert.Equal(["Both.Own Wide.Any Narrow.Text"], Read(types, both, sizeof(int)));
    }

    [Fact]
    public void AClassSharesTheAddressesOfItsOwnFields()
    {
        var types = new Types();
        var holder = types.Explicit("Holder", isValueType: false, [("First", Object, 0), ("Second", String, 0), ("Third", String, 8)]);

        Assert.Equal(["Holder.First Holder.Second"], Read(types, holder, sizeof(long)));
    }

    // The second reference of a pair is at 4 or 8 by the target, so another field shares its address or the first one's.
    [Theory]
    [InlineData(sizeof(int), "Pair.Second Union.At4")]
    [InlineData(sizeof(long), "Pair.Second Union.At8")]
    public void OffsetsAreTheTargets(int nativeIntegerSize, string shared)
    {
        var types = new Types();
        var pair = types.Struct("Pair", [("First", Object), ("Second", Object)]);
        var union = types.Explicit("Union", isValueType: true, [("Pair", pair, 0), ("At4", String, 4), ("At8", String, 8)]);

        Assert.Equal([shared], Read(types, union, nativeIntegerSize));
    }

    [Fact]
    public void GenericStructsNestedStructsAndInlineArraysAreRead()
    {
        var types = new Types();
        var box = types.Generic("Box`1", [("Number", Int32), ("Item", CliTypeIdentity.GenericParameter(false, 0))]);
        var objects = CliTypeIdentity.GenericInstantiation(box, [Object]);
        var strings = CliTypeIdentity.GenericInstantiation(box, [String]);
        var outer = types.Struct("Outer", [("Inner", strings)]);
        var three = types.Struct("Three", [("Element", Object)], inlineArrayLength: 3);
        var union = types.Explicit("Union", isValueType: true, [("Objects", objects, 0), ("Outer", outer, 0), ("Three", three, 0)]);

        Assert.Equal(["Box`1<Object>.Item Box`1<String>.Item Three.Element"], Read(types, union, sizeof(int)));
    }

    // Two instantiations of one struct declare their field as different types.
    [Fact]
    public void AnAddressHasATypeWhereItsReferencesAreDeclaredAsOne()
    {
        var types = new Types();
        var box = types.Generic("Box`1", [("Item", CliTypeIdentity.GenericParameter(false, 0))]);
        var objects = CliTypeIdentity.GenericInstantiation(box, [Object]);
        var strings = CliTypeIdentity.GenericInstantiation(box, [String]);
        var union = types.Explicit("Union", isValueType: true,
            [("Text", String, 0), ("Texts", strings, 0), ("Any", Object, 8), ("Other", strings, 8), ("One", objects, 16), ("Two", objects, 16), ("Three", Object, 16)]);

        Assert.Equal([String, null, Object], PlacedReferenceReaderFactory.Create(types, types, sizeof(int)).Read(union).Select(static address => address.Type));
    }

    // Two ref fields at one address point to one location: what they point to shares an address, and not with the layout's own.
    [Fact]
    public void WhatTwoRefFieldsPointToSharesItsAddresses()
    {
        var types = new Types();
        var pair = types.Struct("Pair", [("First", Object), ("Second", String)]);
        var one = types.Struct("One", [("Only", String)]);
        var refs = types.Explicit("Refs", isValueType: true,
            [("Pair", CliTypeIdentity.ManagedByReference(pair), 0), ("One", CliTypeIdentity.ManagedByReference(one), 0), ("Any", CliTypeIdentity.ManagedByReference(Object), 0),
                ("Number", CliTypeIdentity.ManagedByReference(Int32), 0), ("Other", CliTypeIdentity.ManagedByReference(String), 8), ("Same", CliTypeIdentity.ManagedByReference(String), 8)]);

        Assert.Equal(["Pair.First One.Only Refs.Any", "Refs.Other Refs.Same"], Read(types, refs, sizeof(int)));
        var placed = PlacedReferenceReaderFactory.Create(types, types, sizeof(int)).Read(refs);
        Assert.Equal([null, String], placed.Select(static address => address.Type));
        Assert.Equal([false, false, true, true, true], placed.SelectMany(static address => address.References).Select(static reference => reference.IsPointedTo));
    }

    [Fact]
    public void AnotherLayoutHasNoSharedAddress()
    {
        var types = new Types();
        var pair = types.Struct("Pair", [("First", Object), ("Second", Object)]);

        Assert.Empty(Read(types, pair, sizeof(int)));
    }

    [Fact]
    public void AnAnswerIsKeptAndEveryPartIsRequired()
    {
        var types = new Types();
        var both = types.Explicit("Both", isValueType: true, [("First", Object, 0), ("Second", String, 0)]);
        var reader = PlacedReferenceReaderFactory.Create(types, types, sizeof(int));
        var layouts = new ValueLayoutResolverFactory(new ExplicitValueLayoutResolver());

        Assert.Equal(reader.Read(both), reader.Read(both));
        Assert.Throws<ArgumentNullException>("type", () => reader.Read(null!));
        Assert.Throws<ArgumentNullException>("types", () => new PlacedReferenceReader(null!, types, layouts, WasmTargetLayout.Wasm32));
        Assert.Throws<ArgumentNullException>("fields", () => new PlacedReferenceReader(types, null!, layouts, WasmTargetLayout.Wasm32));
        Assert.Throws<ArgumentNullException>("layouts", () => new PlacedReferenceReader(types, types, null!, WasmTargetLayout.Wasm32));
        Assert.Throws<ArgumentNullException>("target", () => new PlacedReferenceReader(types, types, layouts, null!));
    }

    private static string[] Read(Types types, CliTypeIdentity type, int nativeIntegerSize) =>
        [.. PlacedReferenceReaderFactory.Create(types, types, nativeIntegerSize).Read(type)
            .Select(static address => string.Join(' ', address.References.Select(Name)))];

    private static string Name(PlacedReference reference) => reference.DeclaringType is { Shape: CliTypeShape.GenericInstantiation } type
        ? $"Box`1<{(type.TypeArguments[0] == Object ? "Object" : "String")}>.{reference.Definition.Name}"
        : $"{reference.DeclaringType.CanonicalName.Split('.', '|', ']', ':')[^1]}.{reference.Definition.Name}";

    private sealed class Types : ITypeDefinitionResolver, IFieldRepository
    {
        private readonly Dictionary<CliTypeIdentity, TypeDefinitionModel> _definitions = [];
        private readonly Dictionary<EntityKey, FieldDefinitionModel> _fields = [];

        public CliTypeIdentity Struct(string name, (string Name, CliTypeIdentity Type)[] fields, int inlineArrayLength = 0) =>
            Add(name, true, [.. fields.Select(static field => (field.Name, field.Type, (int?)null))], CliTypeLayoutKind.Sequential, inlineArrayLength);

        public CliTypeIdentity Generic(string name, (string Name, CliTypeIdentity Type)[] fields) => Struct(name, fields);

        public CliTypeIdentity Explicit(string name, bool isValueType, (string Name, CliTypeIdentity Type, int Offset)[] fields) =>
            Add(name, isValueType, [.. fields.Select(static field => (field.Name, field.Type, (int?)field.Offset))], CliTypeLayoutKind.Explicit, 0);

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            _definitions[identity.Shape == CliTypeShape.GenericInstantiation ? identity.ElementType! : identity];

        public FieldDefinitionModel GetField(EntityKey key) => _fields[key];

        private CliTypeIdentity Add(string name, bool isValueType, (string Name, CliTypeIdentity Type, int? Offset)[] fields,
            CliTypeLayoutKind layout, int inlineArrayLength)
        {
            var type = CliTypeIdentity.Named(Assembly, "Tests", name, isValueType);
            var key = new EntityKey(Assembly, 0x02000001 + _definitions.Count);
            var keys = ImmutableArray.CreateBuilder<EntityKey>();
            foreach (var (fieldName, fieldType, offset) in fields.Prepend(("Shared", type, null)))
            {
                var field = new EntityKey(Assembly, 0x04000001 + _fields.Count);
                _fields.Add(field, new(field, key, fieldName, fieldType, isStatic: fieldName == "Shared") { ExplicitOffset = offset });
                keys.Add(field);
            }
            _definitions.Add(type, new(key, "Tests", name, isValueType, keys.ToImmutable(), [])
            {
                LayoutKind = layout,
                InlineArrayLength = inlineArrayLength,
            });
            return type;
        }
    }
}
