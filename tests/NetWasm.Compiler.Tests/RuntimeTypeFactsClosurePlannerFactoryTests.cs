// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using Xunit;

namespace NetWasm.Compiler.Tests;

public sealed class RuntimeTypeFactsClosurePlannerFactoryTests
{
    private static readonly ITypeFinderFactory Finders = StageFixtures.Silent<ITypeFinderFactory>();
    private static readonly ITypeIdentityResolverFactory Identities = StageFixtures.Silent<ITypeIdentityResolverFactory>();
    private static readonly IMetadataIdentityBaseTypeResolverFactory Bases = StageFixtures.Silent<IMetadataIdentityBaseTypeResolverFactory>();
    private static readonly IImplementedInterfaceResolverFactory Interfaces = StageFixtures.Silent<IImplementedInterfaceResolverFactory>();
    private static readonly INullableTypeResolver Nullables = StageFixtures.Silent<INullableTypeResolver>();

    // FoldedTypeObstacleFinderTests has what the planner it makes answers.
    [Fact]
    public void NeedsItsCollaboratorsAndInputs()
    {
        var factory = new RuntimeTypeFactsClosurePlannerFactory(Finders, Identities, Bases, Interfaces, Nullables);

        Assert.Throws<ArgumentNullException>("finders", () => new RuntimeTypeFactsClosurePlannerFactory(null!, Identities, Bases, Interfaces, Nullables));
        Assert.Throws<ArgumentNullException>("identities", () => new RuntimeTypeFactsClosurePlannerFactory(Finders, null!, Bases, Interfaces, Nullables));
        Assert.Throws<ArgumentNullException>("baseTypes", () => new RuntimeTypeFactsClosurePlannerFactory(Finders, Identities, null!, Interfaces, Nullables));
        Assert.Throws<ArgumentNullException>("interfaces", () => new RuntimeTypeFactsClosurePlannerFactory(Finders, Identities, Bases, null!, Nullables));
        Assert.Throws<ArgumentNullException>("nullableTypes", () => new RuntimeTypeFactsClosurePlannerFactory(Finders, Identities, Bases, Interfaces, null!));
        Assert.Throws<ArgumentNullException>("snapshot", () => factory.Create(null!, EmissionFixtures.Services()));
        Assert.Throws<ArgumentNullException>("metadata", () => factory.Create(EmissionFixtures.Snapshot, null!));
    }
}
