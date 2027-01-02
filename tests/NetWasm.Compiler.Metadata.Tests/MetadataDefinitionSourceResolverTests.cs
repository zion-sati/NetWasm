// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class MetadataDefinitionSourceResolverTests
{
    [Fact]
    public void ADefinitionIsInItsAssemblyUnlessAnOlderFileHasIt()
    {
        using var compiled = CompiledAssembly.Of("public class Empty;");
        using var edited = compiled.Parse();
        using var older = compiled.Parse();
        var (gone, there) = (new EntityKey(compiled.Identity, 0x02000009), new EntityKey(compiled.Identity, 0x02000002));
        var resolver = new MetadataDefinitionSourceResolver(new One(edited.Metadata), new Dictionary<EntityKey, MetadataAssemblySnapshot> { [gone] = older.Metadata });

        Assert.Same(older.Metadata, resolver.Resolve(gone));
        Assert.Same(edited.Metadata, resolver.Resolve(there));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("assemblies", () => new MetadataDefinitionSourceResolver(null!, new Dictionary<EntityKey, MetadataAssemblySnapshot>()));
        Assert.Throws<ArgumentNullException>("older", () => new MetadataDefinitionSourceResolver(new One(null!), null!));
        Assert.Throws<ArgumentNullException>("compilation", () => MetadataDefinitionSourceResolverFactory.Create(null!, MetadataActorTestData.CreateAvailabilityValidator()));
    }

    private sealed class One(MetadataAssemblySnapshot assembly) : IMetadataAssemblyResolver
    {
        public MetadataAssemblySnapshot Resolve(AssemblyIdentity identity) => assembly;
    }
}
