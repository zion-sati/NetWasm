// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Tests.Assemblies;
using NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class MetadataMethodInstanceResolverTests
{
    [Fact]
    public void AReferenceIsResolvedInTheMetadataOfTheAssemblyThatHoldsIt()
    {
        using var compiled = CompiledAssembly.Of("public class Empty;");
        using var assembly = ManagedAssemblyTestFactory.Parse("memory/fixture.dll", compiled.Bytes, AssemblyIdentityAliases.Empty,
            new ValueTypeDefinitionStackKindResolver(), NativeImportReaders.Create());
        var sources = new OneSource(assembly.Metadata);
        var references = new RecordingReferences();
        var context = new CliGenericContext([LoweringFixtures.Integer], []);

        var resolved = new MetadataMethodInstanceResolver(sources, references)
            .ResolveMethodInstance(compiled.Identity, 0x0A000001, "Caller", 7, context);

        Assert.Same(references.Method, resolved);
        Assert.Equal(new(compiled.Identity, 0x0A000001), sources.Asked);
        Assert.Equal((assembly.Metadata, 0x0A000001, "Caller", 7, context), references.Asked);
    }

    private sealed class OneSource(MetadataAssemblySnapshot source) : IMetadataDefinitionSourceResolver
    {
        public EntityKey? Asked { get; private set; }

        public MetadataAssemblySnapshot Resolve(EntityKey definition)
        {
            Asked = definition;
            return source;
        }
    }

    private sealed class RecordingReferences : IMetadataMethodReferenceResolver
    {
        public MethodInstanceModel Method { get; } = LoweringFixtures.Method("Target");
        public (MetadataAssemblySnapshot, int, string, int, CliGenericContext?) Asked { get; private set; }

        public MethodInstanceModel Resolve(MetadataAssemblySnapshot source, int metadataToken, string methodDisplayName, int ilOffset,
            CliGenericContext? genericContext = null)
        {
            Asked = (source, metadataToken, methodDisplayName, ilOffset, genericContext);
            return Method;
        }
    }
}
