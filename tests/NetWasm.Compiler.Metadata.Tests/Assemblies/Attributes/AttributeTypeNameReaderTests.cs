// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Attributes;

public sealed class AttributeTypeNameReaderTests
{
    private const string Source = """
        using System;
        namespace Named { public sealed class LocalAttribute : Attribute { } }
        public static class Outer { public sealed class NestedAttribute : Attribute { } }
        public sealed class GenericAttribute<T> : Attribute { }
        [Obsolete, Named.Local, Outer.Nested, Generic<int>] public sealed class Marked { }
        """;

    // A framework's attribute by reference, the assembly's own by definition; a constructed generic one has no name.
    [Fact]
    public void AnAttributeIsNamedByItsConstructorsType()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var names = assembly.Reader.GetTypeDefinition(assembly.Type("Marked")).GetCustomAttributes()
            .Select(handle => CompiledAssembly.Names.Read(assembly.Reader, assembly.Reader.GetCustomAttribute(handle).Constructor)).ToHashSet();

        Assert.Subset(names, new HashSet<string?> { "System.ObsoleteAttribute", "Named.LocalAttribute", "Outer+NestedAttribute", null });
    }

    // A member reference may name a method of this assembly, whose type is then the attribute's.
    [Fact]
    public void AMemberOfAMethodIsNamedByTheMethodsType()
    {
        var builder = new MetadataBuilder();
        builder.AddModule(0, builder.GetOrAddString("A.dll"), builder.GetOrAddGuid(Guid.NewGuid()), default, default);
        builder.AddTypeDefinition(default, default, builder.GetOrAddString("Global"), default, MetadataTokens.FieldDefinitionHandle(1),
            MetadataTokens.MethodDefinitionHandle(1));
        var method = builder.AddMethodDefinition(default, default, builder.GetOrAddString(".ctor"), default, -1, MetadataTokens.ParameterHandle(1));
        var member = builder.AddMemberReference(method, builder.GetOrAddString(".ctor"), default);
        var image = new BlobBuilder();
        new MetadataRootBuilder(builder).Serialize(image, 0, 0);
        using var metadata = MetadataReaderProvider.FromMetadataImage(System.Collections.Immutable.ImmutableArray.Create(image.ToArray()));

        Assert.Equal("Global", CompiledAssembly.Names.Read(metadata.GetMetadataReader(), member));
    }

    [Fact]
    public void AReaderIsRequired() => Assert.Throws<ArgumentNullException>("reader", () => CompiledAssembly.Names.Read(null!, default));
}
