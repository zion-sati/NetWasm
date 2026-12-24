// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class MetadataTypeDefinitionResolverTests
{
    [Theory]
    [InlineData("void", "Void")]
    [InlineData("bool", "Boolean")]
    [InlineData("char", "Char")]
    [InlineData("i1", "SByte")]
    [InlineData("u1", "Byte")]
    [InlineData("i2", "Int16")]
    [InlineData("u2", "UInt16")]
    [InlineData("i4", "Int32")]
    [InlineData("u4", "UInt32")]
    [InlineData("i8", "Int64")]
    [InlineData("u8", "UInt64")]
    [InlineData("f4", "Single")]
    [InlineData("f8", "Double")]
    [InlineData("nativeint", "IntPtr")]
    [InlineData("nativeuint", "UIntPtr")]
    [InlineData("string", "String")]
    [InlineData("object", "Object")]
    [InlineData("typedref", "TypedReference")]
    public void ResolveTypeIdentityMapsEverySupportedPrimitive(
        string primitiveName,
        string typeName)
    {
        var type = Type(new(new("Core"), 1), "System", typeName);
        var availability = MetadataActorTestData.CreateAvailabilityValidator();
        var resolver = new MetadataTypeDefinitionResolver(
            [type],
            ImmutableDictionary<string, string>.Empty,
            new MetadataTypeFinder([type], availability, new TypeNamesakeResolver()),
            availability);

        var result = ((ITypeDefinitionResolver)resolver).ResolveTypeIdentity(
            CliTypeIdentity.Primitive(primitiveName, CliValueKind.I4));

        Assert.Same(type, result);
    }

    [Fact]
    public void APrimitiveWithoutATypeDefinitionIsUnsupported()
    {
        var availability = MetadataActorTestData.CreateAvailabilityValidator();
        var resolver = new MetadataTypeDefinitionResolver([], ImmutableDictionary<string, string>.Empty,
            new MetadataTypeFinder([], availability, new TypeNamesakeResolver()), availability);

        var error = Assert.Throws<CompilerException>(() => ((ITypeDefinitionResolver)resolver).ResolveTypeIdentity(
            CliTypeIdentity.Primitive("unknown", CliValueKind.I4)));

        Assert.Equal(DiagnosticCode.UnsupportedMetadata, error.Diagnostic.Code);
    }

    [Fact]
    public void ResolveTypeIdentityHandlesPrimitiveNamedConstructedAndAliasIdentities()
    {
        var intType = Type(new(new("Core"), 1), "System", "Int32", isValueType: true);
        var genericType = Type(new(new("Implementation"), 2), "Test", "Box`1");
        var types = ImmutableArray.Create(intType, genericType);
        var availability = MetadataActorTestData.CreateAvailabilityValidator();
        var finder = new MetadataTypeFinder(types, availability, new TypeNamesakeResolver());
        var resolver = new MetadataTypeDefinitionResolver(
            types,
            ImmutableDictionary<string, string>.Empty.Add("Facade", "Implementation"),
            finder,
            availability);
        var genericIdentity = CliTypeIdentity.Named(
            new("Facade"), "Test", "Box`1", isValueType: false);

        Assert.Same(
            intType,
            ((ITypeDefinitionResolver)resolver).ResolveTypeIdentity(
                CliTypeIdentity.Primitive("i4", CliValueKind.I4)));
        Assert.Same(
            genericType,
            ((ITypeDefinitionResolver)resolver).ResolveTypeIdentity(genericIdentity));
        Assert.Same(
            genericType,
            ((ITypeDefinitionResolver)resolver).ResolveTypeIdentity(
                CliTypeIdentity.GenericInstantiation(
                    genericIdentity,
                    [CliTypeIdentity.Primitive("i4", CliValueKind.I4)])));
    }

    // A definition found once is kept by identity: resolving again, by the same identity or an equal one, gives it
    // back; a missing identity throws each time; and closed metadata refuses even a kept identity.
    [Fact]
    public void ResolveTypeIdentityKeepsWhatItFoundButNotWhatItMissed()
    {
        var boxType = Type(new(new("Implementation"), 2), "Test", "Box");
        var types = ImmutableArray.Create(boxType);
        var lifetime = new MetadataLifetime();
        var availability = new MetadataAvailabilityValidator(lifetime);
        var resolver = new MetadataTypeDefinitionResolver(
            types,
            ImmutableDictionary<string, string>.Empty,
            new MetadataTypeFinder(types, availability, new TypeNamesakeResolver()),
            availability);
        var box = CliTypeIdentity.Named(new("Implementation"), "Test", "Box", isValueType: false);
        var missing = CliTypeIdentity.Named(new("Implementation"), "Test", "Missing", isValueType: false);

        Assert.Same(boxType, resolver.ResolveTypeIdentity(box));
        Assert.Same(boxType, resolver.ResolveTypeIdentity(box));
        Assert.Same(
            boxType,
            resolver.ResolveTypeIdentity(CliTypeIdentity.Named(new("Implementation"), "Test", "Box", isValueType: false)));
        Assert.Throws<CompilerException>(() => resolver.ResolveTypeIdentity(missing));
        Assert.Throws<CompilerException>(() => resolver.ResolveTypeIdentity(missing));
        lifetime.IsDisposed = true;
        Assert.Throws<ObjectDisposedException>(() => resolver.ResolveTypeIdentity(box));
    }

    [Fact]
    public void ResolveTypeIdentityRejectsNullMalformedAndMissingIdentities()
    {
        var availability = MetadataActorTestData.CreateAvailabilityValidator();
        var resolver = new MetadataTypeDefinitionResolver(
            [],
            ImmutableDictionary<string, string>.Empty,
            new MetadataTypeFinder([], availability, new TypeNamesakeResolver()),
            availability);
        Assert.Throws<ArgumentNullException>(() =>
            ((ITypeDefinitionResolver)resolver).ResolveTypeIdentity(null!));
        Assert.Throws<CompilerException>(() =>
            ((ITypeDefinitionResolver)resolver).ResolveTypeIdentity(
                CliTypeIdentity.SzArray(
                    CliTypeIdentity.Primitive("i4", CliValueKind.I4))));
        Assert.Throws<CompilerException>(() =>
            ((ITypeDefinitionResolver)resolver).ResolveTypeIdentity(
                CliTypeIdentity.Named(new("Missing"), "Test", "Type", false)));
    }

    private static TypeDefinitionModel Type(
        EntityKey key,
        string @namespace,
        string name,
        bool isValueType = false) => new(key, @namespace, name, isValueType, [], []);
}
