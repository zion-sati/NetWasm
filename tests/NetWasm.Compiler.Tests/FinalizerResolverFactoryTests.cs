// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests;

public sealed class FinalizerResolverFactoryTests
{
    private static readonly ITypeFinderFactory Finders = StageFixtures.Silent<ITypeFinderFactory>();
    private static readonly ITypeIdentityResolverFactory Identities = StageFixtures.Silent<ITypeIdentityResolverFactory>();
    private static readonly IMetadataIdentityBaseTypeResolverFactory Bases = StageFixtures.Silent<IMetadataIdentityBaseTypeResolverFactory>();

    [Fact]
    public void NeedsItsCollaboratorsAndInputs()
    {
        var factory = new FinalizerResolverFactory(Finders, Identities, Bases);

        Assert.Throws<ArgumentNullException>("finders", () => new FinalizerResolverFactory(null!, Identities, Bases));
        Assert.Throws<ArgumentNullException>("identities", () => new FinalizerResolverFactory(Finders, null!, Bases));
        Assert.Throws<ArgumentNullException>("baseTypes", () => new FinalizerResolverFactory(Finders, Identities, null!));
        Assert.Throws<ArgumentNullException>("snapshot", () => factory.Create(null!, EmissionFixtures.Services()));
        Assert.Throws<ArgumentNullException>("metadata", () => factory.Create(EmissionFixtures.Snapshot, null!));
    }
}
