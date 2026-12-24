// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.Browser.Tests;

// The browser's toolchain has no wasm-ctor-eval, so its compiler takes the SDK's settings without a startup snapshot.
public sealed class BrowserOptimizationSettingsResolverTests
{
    private static readonly WasmOptimizationSettingsResolver Sdk = new(new ManagedOptimizationModeResolver());

    private readonly BrowserOptimizationSettingsResolver _resolver = new(Sdk);

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void TakesTheSdksSettingsWithoutASnapshot(FinalWasmOptimization preset)
    {
        WasmOptimizationOverrides options = new(LoopRotation: ManagedLoopRotation.Disabled, StartupSnapshot: ManagedStartupSnapshot.Disabled);

        Assert.Equal(Sdk.Resolve(preset) with { StartupSnapshot = StartupSnapshotPolicy.Disabled }, _resolver.Resolve(preset));
        Assert.Equal(Sdk.Resolve(preset, options), _resolver.Resolve(preset, options));
    }

    [Fact]
    public void RefusesARequestedSnapshotAndAMissingResolver()
    {
        var error = Assert.Throws<NotSupportedException>(() =>
            _resolver.Resolve(FinalWasmOptimization.O3, new(StartupSnapshot: ManagedStartupSnapshot.Enabled)));

        Assert.Contains("startup snapshot", error.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => new BrowserOptimizationSettingsResolver(null!));
    }
}
