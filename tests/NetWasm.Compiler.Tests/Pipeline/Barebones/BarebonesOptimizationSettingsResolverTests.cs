// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class BarebonesOptimizationSettingsResolverTests
{
    private static readonly WasmOptimizationSettingsResolver Ordinary = new(new ManagedOptimizationModeResolver());

    [Fact]
    public void OnlyTheComparerCallsChange()
    {
        var settings = Ordinary.Resolve(FinalWasmOptimization.O3, null);

        var resolved = new BarebonesOptimizationSettingsResolver(Ordinary).Resolve(FinalWasmOptimization.O3);

        Assert.Equal(settings with
        {
            DefaultComparerCalls = DefaultComparerCallPolicy.AlwaysDirect,
        }, resolved);
        Assert.NotEqual(settings.DefaultComparerCalls, resolved.DefaultComparerCalls);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ASmallModuleHasVectorLoopsOnlyWhenAskedFor(FinalWasmOptimization preset)
    {
        var resolver = new BarebonesOptimizationSettingsResolver(Ordinary);
        var ordinary = Ordinary.Resolve(preset) with { DefaultComparerCalls = DefaultComparerCallPolicy.AlwaysDirect };
        var none = ordinary with
        {
            LoopVectorization = LoopVectorizationPolicy.Disabled,
            ConditionalLoopVectorization = ConditionalLoopVectorizationPolicy.Disabled,
        };

        Assert.NotEqual(none.LoopVectorization, ordinary.LoopVectorization);
        Assert.NotEqual(none.ConditionalLoopVectorization, ordinary.ConditionalLoopVectorization);
        Assert.Equal(none, resolver.Resolve(preset));
        Assert.Equal(none, resolver.Resolve(preset, new()));
        Assert.Equal(none with { LoopVectorization = ordinary.LoopVectorization },
            resolver.Resolve(preset, new(LoopVectorization: ManagedLoopVectorization.Enabled)));
        Assert.Equal(none with { ConditionalLoopVectorization = ordinary.ConditionalLoopVectorization },
            resolver.Resolve(preset, new(ConditionalLoopVectorization: ManagedConditionalLoopVectorization.Enabled)));
    }

    [Fact]
    public void TheOptionsReachTheOrdinarySettings()
    {
        var settings = Ordinary.Resolve(FinalWasmOptimization.O0, null);
        var overrides = new WasmOptimizationOverrides();
        var asked = new List<object?[]>();

        var resolved = new BarebonesOptimizationSettingsResolver(StageFixtures.Recording<IWasmOptimizationSettingsResolver>(asked, settings))
            .Resolve(FinalWasmOptimization.O0, overrides);

        Assert.Equal(settings with { DefaultComparerCalls = DefaultComparerCallPolicy.AlwaysDirect }, resolved);
        Assert.Equal([FinalWasmOptimization.O0, overrides], Assert.Single(asked));
    }

    [Fact]
    public void NeedsTheOrdinarySettings() =>
        Assert.Throws<ArgumentNullException>("settings", () => new BarebonesOptimizationSettingsResolver(null!));
}
