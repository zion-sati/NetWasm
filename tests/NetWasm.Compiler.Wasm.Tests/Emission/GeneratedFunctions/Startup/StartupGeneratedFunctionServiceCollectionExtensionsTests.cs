// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.Startup;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Wasm.Tests.Emission.GeneratedFunctions.Startup;

public sealed class StartupGeneratedFunctionServiceCollectionExtensionsTests
{
    [Fact]
    public void RegistersFeatureActorsWithContainerManagedLifetime()
    {
        var services = new ServiceCollection();

        var result = services.AddStartupGeneratedFunctionEmission();

        Assert.Same(services, result);
        Assert.Equal(
        [
            (typeof(IStartupPreflightClassifier), typeof(StartupPreflightClassifier), ServiceLifetime.Singleton),
            (typeof(IStartupPreflightMethodSelector), typeof(StartupPreflightMethodSelector), ServiceLifetime.Singleton),
        ], services.Select(static service => (service.ServiceType, service.ImplementationType, service.Lifetime)));
    }
}
