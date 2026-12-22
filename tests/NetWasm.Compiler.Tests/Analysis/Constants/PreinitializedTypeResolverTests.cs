// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// A type initializer whose constructor only stores constants its fields hold is preinitialized with those values, in
// field token order; anything the constructor does besides, a field with data of its own, or a value its field cannot
// hold as the constant fold reads it back keeps the constructor.
public sealed class PreinitializedTypeResolverTests
{
    private static readonly AssemblyIdentity Fixture = new("Preinitialization");
    private static readonly EntityKey OwnerKey = new(Fixture, 0x02000001);
    private static readonly EntityKey ShapeKey = new(Fixture, 0x02000002);
    private static readonly EntityKey ModeKey = new(Fixture, 0x02000003);
    private static readonly EntityKey Initializer = new(Fixture, 0x06000001);
    private static readonly EntityKey First = new(Fixture, 0x04000001);
    private static readonly EntityKey Second = new(Fixture, 0x04000002);
    private static readonly CliTypeIdentity Shape = CliTypeIdentity.Named(Fixture, "Fixture", "Shape", true);
    private static readonly CliTypeIdentity Mode = CliTypeIdentity.Named(Fixture, "Fixture", "Mode", true);
    private static readonly CliTypeIdentity Text = CliTypeIdentity.Named(new("System.Private.CoreLib"), "System", "String", false);
    private static readonly CliTypeIdentity I4 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity F8 = CliTypeIdentity.Primitive("f8", CliValueKind.F8);
    private static readonly CliTypeIdentity U1 = CliTypeIdentity.Primitive("u1", CliValueKind.I4);

    [Fact]
    public void EveryConstantBecomesAValueInFieldTokenOrder()
    {
        var stores = new Stores(new()
        {
            [Second] = new(CliValueKind.F8, 0, 0.5),
            [First] = new(CliValueKind.I4, 42, 0),
        }, complete: true);

        var type = Resolver(stores, Field(First, I4), Field(Second, F8)).Resolve(Initializer);

        Assert.NotNull(type);
        Assert.Equal(OwnerKey, type.Owner);
        Assert.Equal(
            [new PreinitializedField(First, I4, new(CliValueKind.I4, 42, 0)), new PreinitializedField(Second, F8, new(CliValueKind.F8, 0, 0.5))],
            type.Fields.ToArray());
        Assert.Equal([OwnerKey], stores.Owners);
    }

    // A constructor that stores only zeros leaves every field at its default: preinitialized with no values.
    [Fact]
    public void AConstructorThatStoresNothingButZerosHasNoValues()
    {
        var type = Resolver(new Stores([], complete: true, zero: [First]), Field(First, I4)).Resolve(Initializer);

        Assert.NotNull(type);
        Assert.Empty(type.Fields);
    }

    [Fact]
    public void AConstructorThatDoesMoreKeepsItsRun()
    {
        var stores = new Stores(new() { [First] = new(CliValueKind.I4, 1, 0) }, complete: false);

        Assert.Null(Resolver(stores, Field(First, I4)).Resolve(Initializer));
        Assert.Equal([OwnerKey], stores.Owners);
    }

    [Fact]
    public void AFieldWithInitialDataKeepsTheConstructor() =>
        Assert.Null(Resolver(new Stores(new() { [First] = new(CliValueKind.I4, 1, 0) }, complete: true),
            Field(First, I4) with { InitialData = [1, 0, 0, 0] }).Resolve(Initializer));

    [Fact]
    public void AStructFieldKeepsTheConstructor() =>
        Assert.Null(Resolver(new Stores(new() { [First] = new(CliValueKind.I4, 1, 0) }, complete: true),
            Field(First, Shape)).Resolve(Initializer));

    // A double stored in an int field is not a value the field reads back as the fold does.
    [Fact]
    public void AConstantItsFieldCannotHoldKeepsTheConstructor() =>
        Assert.Null(Resolver(new Stores(new() { [First] = new(CliValueKind.F8, 0, 1.5) }, complete: true),
            Field(First, I4)).Resolve(Initializer));

    [Fact]
    public void AnEnumFieldHoldsItsValueAtItsUnderlyingType()
    {
        var type = Resolver(new Stores(new() { [First] = new(CliValueKind.I4, 300, 0) }, complete: true),
            Field(First, Mode)).Resolve(Initializer);

        Assert.Equal([new PreinitializedField(First, U1, new(CliValueKind.I4, 300, 0))], type!.Fields.ToArray());
    }

    [Fact]
    public void AReferenceFieldHoldsNullOrAStringLiteral()
    {
        var stores = new Stores(new()
        {
            [First] = new(CliValueKind.ManagedReference, 0, 0),
            [Second] = new(CliValueKind.ManagedReference, 0, 0, "Hello"),
        }, complete: true);

        var type = Resolver(stores, Field(First, Text), Field(Second, Text)).Resolve(Initializer);

        Assert.Equal(
            [new PreinitializedField(First, Text, new(CliValueKind.ManagedReference, 0, 0)),
             new PreinitializedField(Second, Text, new(CliValueKind.ManagedReference, 0, 0, "Hello"))],
            type!.Fields.ToArray());
    }

    [Fact]
    public void ALiteralInAValueTypeFieldKeepsTheConstructor() =>
        Assert.Null(Resolver(new Stores(new() { [First] = new(CliValueKind.ManagedReference, 0, 0, "Hello") }, complete: true),
            Field(First, I4)).Resolve(Initializer));

    [Fact]
    public void TheEmptyResolverResolvesNothing() => Assert.Null(EmptyPreinitializedTypeResolver.Instance.Resolve(Initializer));

    private static PreinitializedTypeResolver Resolver(Stores stores, params FieldDefinitionModel[] fields)
    {
        var repository = new Repository(fields);
        return new(repository, repository, repository, new ConstantFieldStorageReader(repository), stores);
    }

    private static FieldDefinitionModel Field(EntityKey key, CliTypeIdentity type) =>
        new(key, OwnerKey, "value" + key.MetadataToken, type, true) { IsInitOnly = true };

    private sealed class Stores(Dictionary<EntityKey, StoredConstant> constants, bool complete, EntityKey[]? zero = null)
        : IStaticConstructorStoreReader
    {
        public List<EntityKey> Owners { get; } = [];

        public StaticConstructorStores Read(TypeDefinitionModel owner)
        {
            Owners.Add(owner.Key);
            return new(constants, new HashSet<EntityKey>(zero ?? []), complete);
        }
    }

    private sealed class Repository(FieldDefinitionModel[] fields)
        : IMethodRepository, ITypeRepository, IFieldRepository, ITypeDefinitionResolver
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => key == Initializer
            ? new(Initializer, OwnerKey, ".cctor", true, MethodSignatureModel.Create(CliValueKind.Void), 0)
            : throw new KeyNotFoundException(key.ToString());

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => key == OwnerKey
            ? new(OwnerKey, "Fixture", "Owner", false, [.. fields.Select(static field => field.Key)], [Initializer])
            : throw new KeyNotFoundException(key.ToString());

        public FieldDefinitionModel GetField(EntityKey key) => fields.Single(field => field.Key == key);

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => identity.FullName switch
        {
            "Fixture.Shape" => new(ShapeKey, "Fixture", "Shape", true, [], []),
            "Fixture.Mode" => new(ModeKey, "Fixture", "Mode", true, [], [])
            {
                IsEnum = true,
                EnumUnderlyingType = U1,
            },
            _ => throw new KeyNotFoundException(identity.FullName),
        };
    }
}
