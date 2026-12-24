// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests;

// The attributes a field or a property declares, read from its own row.
public sealed class MemberAttributeDescriptorReaderTests
{
    private const string Source = """
        using System;
        public sealed class FirstAttribute : Attribute;
        public sealed class SecondAttribute : Attribute;
        public class Holder<T>
        {
            [First, Second] public int Marked;
            public int Plain;
            [Second, First] public T? Value { get; set; }
            public T? Bare { get; set; }
        }
        """;

    [Fact]
    public void AFieldsAttributesAreThoseOfTheNameAskedFor()
    {
        using var compiled = CompiledAssembly.Of(Source);
        var names = new MetadataNames();
        var reader = new FieldAttributeDescriptorReader(Sources(compiled), names);

        var read = Assert.Single(reader.Read(compiled.Key(compiled.Field("Marked")), "SecondAttribute"));

        Assert.Equal("SecondAttribute", read.AttributeType.FullName);
        Assert.Equal(compiled.Identity, read.Source);
        Assert.Empty(read.GenericContext.TypeArguments);
        Assert.Empty(reader.Read(compiled.Key(compiled.Field("Marked")), "ThirdAttribute"));
        Assert.Empty(reader.Read(compiled.Key(compiled.Field("Plain")), "FirstAttribute"));
        Assert.Throws<ArgumentException>("attributeFullName", () => reader.Read(compiled.Key(compiled.Field("Marked")), ""));
    }

    [Fact]
    public void APropertysAttributesAreAllReadInTheContextGiven()
    {
        using var compiled = CompiledAssembly.Of(Source);
        var names = new MetadataNames();
        var reader = new PropertyAttributeDescriptorReader(Sources(compiled), names);
        var context = new CliGenericContext([CliTypeIdentity.FromStackKind(CliValueKind.I4)], []);

        var read = reader.Read(compiled.Key(Property(compiled, "Value")), context);

        Assert.Equal(["SecondAttribute", "FirstAttribute"], read.Select(attribute => attribute.AttributeType.FullName));
        Assert.All(read, attribute => Assert.Equal(context, attribute.GenericContext));
        Assert.All(names.Contexts, asked => Assert.Equal(context, asked));
        Assert.Empty(reader.Read(compiled.Key(Property(compiled, "Bare")), context));
    }

    // Every attribute of an assembly or of its module is read once, however often it is asked for.
    [Fact]
    public void AModulesAndAnAssemblysAttributesAreReadOnce()
    {
        using var compiled = CompiledAssembly.Of("""
            [assembly: First, Second]
            [module: Second]
            public sealed class FirstAttribute : System.Attribute;
            public sealed class SecondAttribute : System.Attribute;
            """);
        var ofModule = new MetadataNames();
        var ofAssembly = new MetadataNames();
        var module = new ModuleAttributeDescriptorReader(Sources(compiled), ofModule);
        var assembly = new AssemblyAttributeDescriptorReader(Sources(compiled), ofAssembly);

        Assert.Contains("SecondAttribute", module.Read(compiled.Identity).Select(attribute => attribute.AttributeType.FullName));
        Assert.Superset(new HashSet<string?> { "FirstAttribute", "SecondAttribute" },
            assembly.Read(compiled.Identity, null).Select(attribute => attribute.AttributeType.FullName).ToHashSet());
        var asked = (ofModule.Contexts.Count, ofAssembly.Contexts.Count);
        Assert.Equal(module.Read(compiled.Identity), module.Read(compiled.Identity));
        Assert.Equal(assembly.Read(compiled.Identity, null), assembly.Read(compiled.Identity, null));

        Assert.Equal(asked, (ofModule.Contexts.Count, ofAssembly.Contexts.Count));
    }

    private static PropertyDefinitionHandle Property(CompiledAssembly compiled, string name) => compiled.Reader.PropertyDefinitions
        .Single(handle => compiled.Reader.GetString(compiled.Reader.GetPropertyDefinition(handle).Name) == name);

    private static ImmutableDictionary<AssemblyIdentity, MetadataAssemblySnapshot> Sources(CompiledAssembly compiled) =>
        ImmutableDictionary<AssemblyIdentity, MetadataAssemblySnapshot>.Empty.Add(compiled.Identity, new(
            compiled.Identity, compiled.Reader, new Dictionary<int, TypeDefinitionModel>(), new Dictionary<int, FieldDefinitionModel>(),
            new Dictionary<int, MethodDefinitionModel>(), new Dictionary<int, EntityHandle>()));

    // Names a type definition as metadata does, and records the contexts it was asked in.
    private sealed class MetadataNames : IMetadataSignatureTypeResolver
    {
        public List<CliGenericContext?> Contexts { get; } = [];

        public CliTypeIdentity Resolve(MetadataAssemblySnapshot source, EntityHandle handle, CliGenericContext? genericContext = null)
        {
            Contexts.Add(genericContext);
            // Roslyn adds attributes of the framework's to an assembly and its module.
            var name = handle.Kind == HandleKind.TypeDefinition
                ? source.Reader.GetTypeDefinition((TypeDefinitionHandle)handle).Name
                : source.Reader.GetTypeReference((TypeReferenceHandle)handle).Name;
            return CliTypeIdentity.Named(source.Identity, "", source.Reader.GetString(name), false);
        }
    }
}
