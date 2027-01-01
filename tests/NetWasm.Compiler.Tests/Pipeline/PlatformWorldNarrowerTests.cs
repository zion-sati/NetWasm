// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Pipeline;

public sealed class PlatformWorldNarrowerTests
{
    private static readonly PlatformWorldCapabilities World = PlatformWorldCapabilities.Of(true, true, true) with
    {
        EventLoop = true,
        MonotonicClock = true,
        ProcessExit = true,
        HostEventLoop = true,
        HostFilesCanComeLater = true,
        Wasi = true,
        JavaScriptHost = true,
    };

    private static readonly PlatformWorldCapabilities Unhosted = World with
    {
        EventLoop = false,
        MonotonicClock = false,
        ProcessExit = false,
        HostEventLoop = false,
        HostFilesCanComeLater = false,
        Wasi = false,
    };

    [Fact]
    public void AnUnhostedModuleHasNoneOfTheRuntimesWorld() =>
        Assert.Equal(Unhosted, new UnhostedWorldNarrower().Narrow(World, EmissionFixtures.Options));

    [Fact]
    public void OnlyAPlainCoreModulesWorldIsNarrowed()
    {
        var worlds = new PlainCoreModuleWorldNarrower(new UnhostedWorldNarrower());

        Assert.Same(World, worlds.Narrow(World, EmissionFixtures.Options));
        Assert.Equal(Unhosted, worlds.Narrow(World, EmissionFixtures.Options with { PlainCoreModule = true }));
    }

    [Fact]
    public void NeedsAWorldAndOptions()
    {
        var worlds = new PlainCoreModuleWorldNarrower(new UnhostedWorldNarrower());

        Assert.Throws<ArgumentNullException>("unhosted", () => new PlainCoreModuleWorldNarrower(null!));
        Assert.Throws<ArgumentNullException>("world", () => worlds.Narrow(null!, EmissionFixtures.Options));
        Assert.Throws<ArgumentNullException>("options", () => worlds.Narrow(World, null!));
        Assert.Throws<ArgumentNullException>("world", () => new UnhostedWorldNarrower().Narrow(null!, EmissionFixtures.Options));
    }
}
