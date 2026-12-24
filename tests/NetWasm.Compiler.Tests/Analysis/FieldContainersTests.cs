// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// A field read through a slot that may hold a pointer (a byref, an `in` parameter's modified byref, an unmanaged pointer,
// a native integer, a slot without a type) lives in an object when its type is a class, in a primitive's storage when
// its type is a primitive or an enum (an int[] may be an enum's array), and in a struct otherwise; an operand that names
// no field may live anywhere. Read through a slot holding a value or an object, it is as an object's: only a store to
// the slot changes it. A
// store of a whole value overwrites any value type's fields when it stores a struct, an enum, a type parameter or a type
// not known, only a primitive's own field when it stores a primitive, a pointer or a byref, and no field when it stores
// a reference, which no value-type field lives in.
public sealed class FieldContainersTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");

    [Theory]
    [InlineData("Fixture", "Node", false, false, "Object")]
    [InlineData("Fixture", "Pair", true, false, "Struct")]
    [InlineData("System", "Int32", true, false, "Primitive")]
    [InlineData("System", "Double", true, false, "Primitive")]
    [InlineData("Fixture", "Color", true, true, "Primitive")]
    public void AFieldLivesInItsDeclaringTypesKindOfValue(string @namespace, string name, bool isValueType, bool isEnum,
        string expected)
    {
        var type = new EntityKey(Assembly, 0x02000002);
        var field = new EntityKey(Assembly, 0x04000001);
        var containers = new FieldContainers(
            new Types(new TypeDefinitionModel(type, @namespace, name, isValueType, [field], []) { IsEnum = isEnum }),
            new Fields(new FieldDefinitionModel(field, type, "Value", CliValueKind.I4, false)), new SlotDeclaredTypeReader(new ArgumentTypeReader()));

        Assert.Equal(expected, containers.Of(Body(Pair), (true, 0), new CilOperand.Entity(field)).ToString());
    }

    // A field of a generic instantiation, such as Pair<int>.A: the kind comes from its definition's declaring type.
    [Theory]
    [InlineData(true, "Struct")]
    [InlineData(false, "Object")]
    public void AnInstantiatedFieldLivesInItsDefinitionsDeclaringTypesKind(bool isValueType, string expected)
    {
        var type = new EntityKey(Assembly, 0x02000002);
        var definition = new FieldDefinitionModel(new EntityKey(Assembly, 0x04000001), type, "A", CliValueKind.I4, false);
        var containers = new FieldContainers(new Types(new TypeDefinitionModel(type, "Fixture", "Pair`1", isValueType, [definition.Key], [])),
            new Fields(), new SlotDeclaredTypeReader(new ArgumentTypeReader()));
        var instantiated = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Assembly, "Fixture", "Pair`1", isValueType),
            [CliTypeIdentity.FromStackKind(CliValueKind.I4)]);
        var operand = new CilOperand.FieldInstance(new(definition, instantiated, CliTypeIdentity.FromStackKind(CliValueKind.I4)));

        Assert.Equal(expected, containers.Of(Body(Pair), (true, 0), operand).ToString());
    }

    [Fact]
    public void AnOperandNamingNoFieldMayLiveAnywhere() =>
        Assert.Equal(FieldContainer.Unknown,
            new FieldContainers(new Types(), new Fields(), new SlotDeclaredTypeReader(new ArgumentTypeReader())).Of(Body(Pair), (true, 0), new CilOperand.Index(0)));

    [Theory]
    [InlineData("byref", "Struct")]
    [InlineData("in", "Struct")]
    [InlineData("pointer", "Struct")]
    [InlineData("native int", "Struct")]
    [InlineData("untyped", "Struct")]
    [InlineData("value", "Object")]
    [InlineData("object", "Object")]
    [InlineData("int", "Object")]
    [InlineData("type parameter", "Object")]
    public void ASlotHoldingAValueOrAnObjectIsChangedOnlyByItsStores(string slot, string expected)
    {
        var type = new EntityKey(Assembly, 0x02000002);
        var field = new EntityKey(Assembly, 0x04000001);
        var containers = new FieldContainers(
            new Types(new TypeDefinitionModel(type, "Fixture", "Pair", true, [field], [])),
            new Fields(new FieldDefinitionModel(field, type, "A", CliValueKind.I4, false)), new SlotDeclaredTypeReader(new ArgumentTypeReader()));
        var body = slot switch
        {
            "byref" => Body(Pair),
            "in" => Body(CliTypeIdentity.Modified(Pair, CliTypeIdentity.Named(Assembly, "System.Runtime.InteropServices",
                "InAttribute", isValueType: false), isRequired: true)),
            "pointer" => Body(CliTypeIdentity.UnmanagedPointer(PairValue)),
            "native int" => Body(CliTypeIdentity.FromStackKind(CliValueKind.NativeInt)),
            "untyped" => Body(),
            "value" => Body(PairValue),
            "object" => Body(CliTypeIdentity.Named(Assembly, "Fixture", "Node", isValueType: false)),
            "int" => Body(CliTypeIdentity.FromStackKind(CliValueKind.I4)),
            "type parameter" => Body(CliTypeIdentity.GenericParameter(method: true, 0)),
            _ => throw new KeyNotFoundException(slot),
        };

        Assert.Equal(expected, containers.Of(body, (true, 0), new CilOperand.Entity(field)).ToString());
    }

    // A local has its signature's type, and none when a pass added it without one; an instance method's argument 0 is
    // `this`, which the signature does not give (a struct method's is a byref), and argument n is its parameter n - 1.
    [Theory]
    [InlineData(false, 0, "Object")]
    [InlineData(false, 1, "Struct")]
    [InlineData(true, 0, "Struct")]
    [InlineData(true, 1, "Object")]
    [InlineData(true, 2, "Struct")]
    public void ASlotHasItsLocalsOrItsInstanceMethodsParametersType(bool argument, int index, string expected)
    {
        var type = new EntityKey(Assembly, 0x02000002);
        var field = new EntityKey(Assembly, 0x04000001);
        var containers = new FieldContainers(
            new Types(new TypeDefinitionModel(type, "Fixture", "Pair", true, [field], [])),
            new Fields(new FieldDefinitionModel(field, type, "A", CliValueKind.I4, false)), new SlotDeclaredTypeReader(new ArgumentTypeReader()));
        var body = new CilMethodBody(
            new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Probe", false,
                new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [PairValue, Pair]), 0),
            1, [CliValueKind.ValueType, CliValueKind.ManagedReference],
            [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())])
        { LocalSignatureTypes = [PairValue] };

        Assert.Equal(expected, containers.Of(body, (argument, index), new CilOperand.Entity(field)).ToString());
    }

    private static readonly CliTypeIdentity PairValue = CliTypeIdentity.Named(Assembly, "Fixture", "Pair", isValueType: true);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.ManagedByReference(PairValue);

    // A static method of the parameters, so argument 0 is the first; none, so argument 0 has no type.
    private static CilMethodBody Body(params CliTypeIdentity[] parameters) => new(
        new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Probe", true,
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [.. parameters]), 0),
        1, [], [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())]);

    private sealed class Types(params TypeDefinitionModel[] types) : ITypeRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) =>
            System.Array.Find(types, type => type.Key == key) ?? throw new KeyNotFoundException();
    }

    private sealed class Fields(params FieldDefinitionModel[] fields) : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) =>
            System.Array.Find(fields, field => field.Key == key) ?? throw new KeyNotFoundException();
    }
}
