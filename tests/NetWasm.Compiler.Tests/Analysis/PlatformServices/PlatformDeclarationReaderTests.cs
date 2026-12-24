// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Analysis.PlatformServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.PlatformServices;

public sealed class PlatformDeclarationReaderTests
{
    // CoreLib declares no platform for the program, and an attribute read for having no name of its own is another's.
    [Fact]
    public void ReadsEachAssemblysPlatformButCoreLibs()
    {
        var types = new PlatformTypes();
        var other = types.Define("App", "GenericAttribute");
        var attributes = new Attributes(types.Attribute, other);
        var reader = new PlatformDeclarationReader(attributes, types, types, types);
        using var coreLib = Load(PlatformTypes.CoreLib.Name);
        using var host = Load("Host");
        using var application = Load(PlatformTypes.Application.Name);
        var metadata = new MetadataCompilationSnapshot([coreLib, host, application], application.Identity, [], [], []);

        var declarations = reader.Read(metadata);

        Assert.Equal([host.Identity, application.Identity], declarations.Select(declaration => declaration.Assembly));
        Assert.All(declarations, declaration => Assert.Equal(types.Attribute, declaration.Attribute.AttributeType));
        Assert.Equal([host.Identity, application.Identity], attributes.Reads);
    }

    [Fact]
    public void RejectsMissingMetadata()
    {
        var types = new PlatformTypes();
        Assert.Throws<ArgumentNullException>(() =>
            new PlatformDeclarationReader(new Attributes(types.Attribute, types.Attribute), types, types, types).Read(null!));
    }

    private static ManagedAssembly Load(string name)
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(0, metadata.GetOrAddString(name + ".dll"), metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
        metadata.AddAssembly(metadata.GetOrAddString(name), new Version(0, 0, 0, 0), default, default, default, AssemblyHashAlgorithm.None);
        metadata.AddTypeDefinition(default, default, metadata.GetOrAddString("<Module>"), default,
            MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
        var image = new BlobBuilder();
        new ManagedPEBuilder(new(imageCharacteristics: Characteristics.Dll), new(metadata), new()).Serialize(image);
        return new ManagedAssemblyLoader(new Image(image.ToArray()), new ValueTypeDefinitionStackKindResolver(),
            new NativeImportDeclarationReader(new NativeParameterFactsReader(), new NativeImportAttributeReader()),
            new NativeCallbackDeclarationReader()).Load(name + ".dll");
    }

    private sealed class Image(byte[] bytes) : IManagedAssemblyImageReader
    {
        public byte[] Read(string path) => bytes;
    }

    // Every assembly declares the platform attribute and another one.
    private sealed class Attributes(CliTypeIdentity platform, CliTypeIdentity other) :
        IAssemblyAttributeDescriptorReaderFactory, IAssemblyAttributeDescriptorReader
    {
        public List<AssemblyIdentity> Reads { get; } = [];

        public IAssemblyAttributeDescriptorReader Create(MetadataCompilationSnapshot metadata,
            ITypeDefinitionResolver definitions, ITypeIdentityResolver identities) => this;

        public ImmutableArray<CustomAttributeDescriptor> Read(AssemblyIdentity assembly, string? attributeFullName)
        {
            Assert.Equal(PlatformTypes.AttributeName, attributeFullName);
            Reads.Add(assembly);
            return [new(assembly, 1, 1, other, new([], [])), new(assembly, 2, 2, platform, new([], []))];
        }
    }
}
