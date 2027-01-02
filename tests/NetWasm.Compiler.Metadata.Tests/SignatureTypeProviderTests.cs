// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TypeNames;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class SignatureTypeProviderTests
{
    [Fact]
    public void AppliesTypeForwardersToDefinitionsLocalReferencesAndNestedReferences()
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(0, metadata.GetOrAddString("Backport.dll"),
            metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
        var outer = metadata.AddTypeDefinition(TypeAttributes.Public,
            metadata.GetOrAddString("Example"), metadata.GetOrAddString("Outer"),
            default, default, default);
        var nested = metadata.AddTypeDefinition(TypeAttributes.NestedPublic,
            default, metadata.GetOrAddString("Nested"), default, default, default);
        metadata.AddNestedType(nested, outer);
        var local = metadata.AddTypeReference(MetadataTokens.EntityHandle(1),
            metadata.GetOrAddString("Example"), metadata.GetOrAddString("Outer"));
        var nestedReference = metadata.AddTypeReference(local, default, metadata.GetOrAddString("Nested"));
        var unrelatedAssembly = metadata.AddAssemblyReference(metadata.GetOrAddString("Unrelated"),
            new Version(1, 0), default, default, default, default);
        var unrelated = metadata.AddTypeReference(unrelatedAssembly,
            metadata.GetOrAddString("Example"), metadata.GetOrAddString("Outer"));
        var image = new BlobBuilder();
        new MetadataRootBuilder(metadata).Serialize(image, 0, 0);
        using var readerProvider = MetadataReaderProvider.FromMetadataImage(image.ToImmutableArray());
        var reader = readerProvider.GetMetadataReader();
        var source = new AssemblyIdentity("Backport");
        var platform = new AssemblyIdentity("Platform");
        var nestedPlatform = new AssemblyIdentity("NestedPlatform");
        var forwards = ImmutableDictionary<(AssemblyIdentity, string), AssemblyIdentity>.Empty
            .Add((source, "Example.Outer"), platform)
            .Add((source, "Example.Outer+Nested"), nestedPlatform);
        var aliases = new AssemblyIdentityAliases(ImmutableDictionary<string, string>.Empty
            .Add("Backport", "Fallback"), forwards);
        var provider = SignatureTypeProviderFactory.Create(source, reader, aliases);

        Assert.Equal(platform, provider.GetTypeFromDefinition(reader, outer, 0x12).Assembly);
        Assert.Equal(nestedPlatform, provider.GetTypeFromDefinition(reader, nested, 0x12).Assembly);
        Assert.Equal(platform, provider.GetTypeFromReference(reader, local, 0x12).Assembly);
        var nestedIdentity = provider.GetTypeFromReference(reader, nestedReference, 0x12);
        Assert.Equal(nestedPlatform, nestedIdentity.Assembly);
        Assert.Equal("Example.Outer+Nested", nestedIdentity.FullName);
        Assert.Equal(new AssemblyIdentity("Unrelated"),
            provider.GetTypeFromReference(reader, unrelated, 0x12).Assembly);
    }

    [Fact]
    public void AccessorMatchingCanPreserveNonCallingConventionModifiers()
    {
        var provider = SignatureTypeProviderFactory.Create(new("System.Runtime"), preserveCustomModifiers: true);
        var element = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var modifier = CliTypeIdentity.Named(new("System.Runtime"),
            "System.Runtime.CompilerServices", "IsExternalInit", false);
        var result = provider.GetModifiedType(modifier, element, isRequired: true);
        Assert.Equal(CliTypeShape.Modified, result.Shape);
        Assert.Same(element, result.ElementType);
        Assert.Same(modifier, result.CustomModifier);
        Assert.True(result.IsRequiredModifier);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResolvesGenericArgumentsOnlyFromTheMatchingContextAndPosition(bool method)
    {
        var provider = Assert.IsAssignableFrom<ISignatureTypeProvider<CliTypeIdentity, object?>>(
            SignatureTypeProviderFactory.Create(new("System.Runtime")));
        Func<object?, int, CliTypeIdentity> resolve = method
            ? provider.GetGenericMethodParameter
            : provider.GetGenericTypeParameter;
        var typeArgument = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var methodArgument = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
        var context = new CliGenericContext([typeArgument], [methodArgument]);

        Assert.Same(method ? methodArgument : typeArgument, resolve(context, 0));
        Assert.Equal(CliTypeIdentity.GenericParameter(method, 1), resolve(context, 1));
        Assert.Equal(CliTypeIdentity.GenericParameter(method, 0), resolve(null, 0));
        Assert.Equal(CliTypeIdentity.GenericParameter(method, 0),
            resolve(new CliGenericContext(default, default), 0));
    }

    [Fact]
    public void ProvidesStandardSignatureShapesThroughItsPublicContract()
    {
        var provider = SignatureTypeProviderFactory.Create(new("System.Runtime"));
        var element = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var signature = provider.GetArrayType(
            element,
            new ArrayShape(1, ImmutableArray<int>.Empty, ImmutableArray<int>.Empty));

        Assert.Equal(CliTypeShape.Array, signature.Shape);
        Assert.Equal(CliTypeShape.FunctionPointer, provider.GetFunctionPointerType(
            new(default, element, 0, 0, [])).Shape);
        Assert.Same(element, provider.GetPinnedType(element));
        Assert.Equal(CliTypeShape.UnmanagedPointer, provider.GetPointerType(element).Shape);
        Assert.Equal(CliTypeShape.ManagedByReference, provider.GetByReferenceType(element).Shape);
        Assert.Equal(CliTypeShape.SzArray, provider.GetSZArrayType(element).Shape);
        Assert.Same(element, provider.GetModifiedType(
            CliTypeIdentity.Primitive("i4", CliValueKind.I4), element, isRequired: true));

        var fallback = provider.GetGenericTypeParameter(null, 0);
        Assert.Equal(CliTypeShape.GenericTypeParameter, fallback.Shape);
        Assert.Same(
            element,
            provider.GetGenericTypeParameter(
                new CliGenericContext([element], []),
                0));
    }

    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)1)]
    [InlineData((byte)5)]
    [InlineData((byte)9)]
    public void PreservesFunctionPointerHeaderAndCallingConventionModifiers(byte header)
    {
        var provider = SignatureTypeProviderFactory.Create(new("System.Runtime"));
        var element = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var modifier = CliTypeIdentity.Named(new("System.Runtime"),
            "System.Runtime.CompilerServices", "CallConvCdecl", false);
        var modified = provider.GetModifiedType(modifier, element, isRequired: false);
        var required = provider.GetModifiedType(modifier, element, isRequired: true);
        var pointer = provider.GetFunctionPointerType(new(new(header), modified, 1, 0, [element]));

        Assert.Equal(CliTypeShape.Modified, modified.Shape);
        Assert.Same(element, modified.ElementType);
        Assert.Same(modifier, modified.CustomModifier);
        Assert.False(modified.IsRequiredModifier);
        Assert.True(required.IsRequiredModifier);
        Assert.NotEqual(modified, required);
        Assert.Equal(CliTypeShape.FunctionPointer, pointer.Shape);
        Assert.Equal(CliValueKind.NativeInt, pointer.StackKind);
        Assert.Equal(header, pointer.FunctionPointerSignature!.Header);
        Assert.Equal(1, pointer.FunctionPointerSignature.RequiredParameterCount);
        Assert.Equal(0, pointer.FunctionPointerSignature.GenericArity);
        Assert.Equal(modified, pointer.FunctionPointerSignature.Signature.ReturnSignatureType);
        Assert.Equal(element, Assert.Single(pointer.FunctionPointerSignature.Signature.ParameterSignatureTypes));
        Assert.NotEqual(CliTypeIdentity.UnmanagedPointer(element), pointer);
    }

    [Fact]
    public void RetainsTypedReferenceIdentityForUnreachableDesktopSignatures()
    {
        var provider = SignatureTypeProviderFactory.Create(new("System.Runtime"));

        var identity = provider.GetPrimitiveType(PrimitiveTypeCode.TypedReference);

        Assert.Equal(CliTypeShape.Primitive, identity.Shape);
        Assert.Equal("primitive:typedref", identity.CanonicalName);
        Assert.Equal(CliValueKind.ValueType, identity.StackKind);
    }

    [Fact]
    public void DecodesTypeSpecificationsThroughItsPublicContract()
    {
        using var assets = TestAssets.Create();
        using var assembly = ManagedAssemblyTestFactory.Load(assets.CoreLib);
        Assert.True(assembly.Reader.GetTableRowCount(TableIndex.TypeSpec) > 0);
        var handle = MetadataTokens.TypeSpecificationHandle(1);
        var provider = SignatureTypeProviderFactory.Create(assembly.Identity, assembly.Reader);

        var identity = provider.GetTypeFromSpecification(
            assembly.Reader,
            new CliGenericContext([], []),
            handle,
            0x12);

        Assert.NotNull(identity);
    }

    [Fact]
    public void RejectsUnknownNamedSignatureKindThroughItsPublicContract()
    {
        using var assets = TestAssets.Create();
        using var assembly = ManagedAssemblyTestFactory.Load(assets.CoreLib);
        var provider = SignatureTypeProviderFactory.Create(assembly.Identity, assembly.Reader);

        Assert.Throws<CompilerException>(() => provider.GetTypeFromDefinition(
            assembly.Reader,
            MetadataTokens.TypeDefinitionHandle(1),
            0xff));
    }

    [Fact]
    public void HandlesEveryRuntimePrimitiveCodeAndRejectsUnknownCodes()
    {
        var provider = SignatureTypeProviderFactory.Create(new("System.Runtime"));

        foreach (var code in Enum.GetValues<PrimitiveTypeCode>())
        {
            _ = provider.GetPrimitiveType(code);
        }

        Assert.Throws<CompilerException>(() => provider.GetPrimitiveType(
            (PrimitiveTypeCode)0xff));
    }

    [Fact]
    public void ResolvesAssemblyAndNestedTypeReferenceScopes()
    {
        using var assembly = ManagedAssemblyTestFactory.Load(
            typeof(SignatureTypeProviderTests).Assembly.Location);
        var provider = SignatureTypeProviderFactory.Create(assembly.Identity, assembly.Reader);
        var references = assembly.Reader.TypeReferences
            .Select(handle => provider.GetTypeFromReference(assembly.Reader, handle, 0x12))
            .ToArray();

        Assert.NotEmpty(references);
        Assert.Contains(references, type => type.FullName?.Contains('+') == true);
    }

    [Fact]
    public void ResolvesEnumDefinitionsAndNestedDefinitionNames()
    {
        using var assembly = ManagedAssemblyTestFactory.Load(typeof(DayOfWeek).Assembly.Location);
        var provider = SignatureTypeProviderFactory.Create(assembly.Identity, assembly.Reader);
        var definitions = assembly.Reader.TypeDefinitions
            .Select(handle => provider.GetTypeFromDefinition(
                assembly.Reader,
                handle,
                0x11))
            .ToArray();

        Assert.Contains(definitions, type => type.FullName == "System.DayOfWeek");
        Assert.Contains(definitions, type => type.FullName?.Contains('+') == true);
    }

    [Fact]
    public void ResolvesEnumDefinitionsUsingTheReaderArgumentWhenNoOwningReaderExists()
    {
        using var assembly = ManagedAssemblyTestFactory.Load(typeof(DayOfWeek).Assembly.Location);
        var provider = SignatureTypeProviderFactory.Create(assembly.Identity);

        var enumHandle = assembly.Reader.TypeDefinitions.Single(handle =>
            assembly.Reader.GetString(assembly.Reader.GetTypeDefinition(handle).Name) ==
            nameof(DayOfWeek));
        var identity = provider.GetTypeFromDefinition(
            assembly.Reader,
            enumHandle,
            0x11);

        Assert.Equal("System.DayOfWeek", identity.FullName);
    }

    [Fact]
    public void ResolvesTypeReferencesOwnedByTheCurrentModuleOrAnotherModule()
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(
            0,
            metadata.GetOrAddString("Synthetic.netmodule"),
            metadata.GetOrAddGuid(Guid.NewGuid()),
            default,
            default);
        var module = metadata.AddModuleReference(
            metadata.GetOrAddString("Referenced.netmodule"));
        metadata.AddTypeReference(
            (ModuleDefinitionHandle)MetadataTokens.Handle(1),
            metadata.GetOrAddString(""),
            metadata.GetOrAddString("LocalType"));
        metadata.AddTypeReference(
            module,
            metadata.GetOrAddString("Nested"),
            metadata.GetOrAddString("ReferencedType"));
        var root = new MetadataRootBuilder(metadata);
        var image = new BlobBuilder();
        root.Serialize(image, 1, 0);
        using var provider = MetadataReaderProvider.FromMetadataImage(image.ToImmutableArray());
        var reader = provider.GetMetadataReader();
        var signatureProvider = SignatureTypeProviderFactory.Create(new("Synthetic"), reader);

        var identities = reader.TypeReferences
            .Select(handle => signatureProvider.GetTypeFromReference(reader, handle, 0x12))
            .ToArray();

        Assert.Contains(identities, identity => identity.FullName == "LocalType");
        Assert.Contains(identities, identity => identity.FullName == "Nested.ReferencedType");
    }

    [Fact]
    public void DoesNotTreatAnUnrelatedTypeDefinitionBaseAsSystemEnum()
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(
            0,
            metadata.GetOrAddString("Synthetic.netmodule"),
            metadata.GetOrAddGuid(Guid.NewGuid()),
            default,
            default);
        var baseType = metadata.AddTypeDefinition(
            TypeAttributes.Public,
            metadata.GetOrAddString(""),
            metadata.GetOrAddString("Base"),
            default,
            default,
            default);
        var derivedType = metadata.AddTypeDefinition(
            TypeAttributes.Public,
            metadata.GetOrAddString(""),
            metadata.GetOrAddString("Derived"),
            baseType,
            default,
            default);
        var root = new MetadataRootBuilder(metadata);
        var image = new BlobBuilder();
        root.Serialize(image, 1, 0);
        using var provider = MetadataReaderProvider.FromMetadataImage(image.ToImmutableArray());
        var reader = provider.GetMetadataReader();

        var identity = SignatureTypeProviderFactory.Create(new("Synthetic"))
            .GetTypeFromDefinition(reader, derivedType, 0x11);

        Assert.Equal("Derived", identity.FullName);
    }

    [Fact]
    public void ItsCollaboratorsAreRequired()
    {
        var names = new TypeDefinitionNameReader();
        var references = new TypeReferenceIdentityReader();
        var enums = new EnumBaseChecker();
        Assert.Throws<ArgumentNullException>("names", () => new SignatureTypeProvider(new("A"), null, AssemblyIdentityAliases.Empty, false, null!, names, references, enums));
        Assert.Throws<ArgumentNullException>("definitions", () => new SignatureTypeProvider(new("A"), null, AssemblyIdentityAliases.Empty, false, DefinitionNames.Image, null!, references, enums));
        Assert.Throws<ArgumentNullException>("references", () => new SignatureTypeProvider(new("A"), null, AssemblyIdentityAliases.Empty, false, DefinitionNames.Image, names, null!, enums));
        Assert.Throws<ArgumentNullException>("enums", () => new SignatureTypeProvider(new("A"), null, AssemblyIdentityAliases.Empty, false, DefinitionNames.Image, names, references, null!));
    }
}
