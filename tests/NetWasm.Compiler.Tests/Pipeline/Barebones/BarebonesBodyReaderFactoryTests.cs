// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class BarebonesBodyReaderFactoryTests
{
    [Fact]
    public void MissingPartsAreRefused()
    {
        var bodies = EmissionFixtures.Fake<IMethodBodyReaderFactory>(static (_, _) => null);
        var types = EmissionFixtures.Fake<ITypeFinderFactory>(static (_, _) => null);
        var methods = EmissionFixtures.Fake<IMethodRepositoryFactory>(static (_, _) => null);
        var instances = EmissionFixtures.Fake<IMethodInstanceResolverFactory>(static (_, _) => null);

        Assert.Throws<ArgumentNullException>("bodies", () => new BarebonesBodyReaderFactory(null!, types, methods, instances));
        Assert.Throws<ArgumentNullException>("types", () => new BarebonesBodyReaderFactory(bodies, null!, methods, instances));
        Assert.Throws<ArgumentNullException>("methods", () => new BarebonesBodyReaderFactory(bodies, types, null!, instances));
        Assert.Throws<ArgumentNullException>("methodInstances", () => new BarebonesBodyReaderFactory(bodies, types, methods, null!));
    }
}
