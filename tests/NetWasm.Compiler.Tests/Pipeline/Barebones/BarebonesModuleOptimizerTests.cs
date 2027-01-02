// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class BarebonesModuleOptimizerTests
{
    private static readonly WasmOptimizationSettings Settings = EmissionFixtures.Settings() with
    {
        Converge = true,
        RelaxedSimd = true,
        LoopValueHolding = LoopValueHoldingPolicy.InnermostLoops,
    };

    private readonly StageCapabilities _capabilities = new();

    // The addresses below 1024 are the program's too, so no pass may take them for unused.
    [Theory]
    [InlineData(WasmTarget.Wasm32, "wasm32", true)]
    [InlineData(WasmTarget.Wasm64, "wasm64", false)]
    public void AModuleIsOptimizedAtTheCompilesLevel(WasmTarget target, string width, bool exceptions)
    {
        var overrides = new WasmOptimizationOverrides();
        var options = EmissionFixtures.Options with
        {
            Target = target,
            Optimization = FinalWasmOptimization.O3,
            OptimizationOverrides = overrides,
            IntermediateOutputPath = "obj",
        };

        Assert.Equal([9], Optimizer().Optimize([1, 2], options, exceptions));

        Assert.Equal([FinalWasmOptimization.O3, overrides], _capabilities.ArgumentsOf<IWasmOptimizationSettingsResolver>());
        Assert.Equal([Path.Combine("obj", "barebones.wasm")], _capabilities.ArgumentsOf<IComponentPackageWorkspaceFactory>());
        var written = _capabilities.ArgumentsOf<IByteFileWriter>();
        Assert.Equal(Path.Combine("work", "linked.wasm"), written[0]);
        Assert.Equal([1, 2], Assert.IsType<byte[]>(written[1]));
        var optimized = Path.Combine("work", "optimized.wasm");
        var arguments = _capabilities.ArgumentsOf<IComponentCoreModuleOptimizer>();
        Assert.Equal([Path.Combine("work", "linked.wasm"), optimized], arguments[..2]);
        Assert.Equal(width, Assert.IsType<ComponentTarget>(arguments[2]).Width);
        Assert.Equal([Settings.BackendPreset, true, false, false, false, Settings.LoopBranchLayout, Settings.CommutativeOperandOrder, LoopValueHoldingPolicy.InnermostLoopsKeepingTraps, true, exceptions], arguments[3..]);
        Assert.Equal([optimized], _capabilities.ArgumentsOf<IByteFileReader>());
        Assert.Equal(typeof(IDirectoryDeleter), _capabilities.Calls[^1].Capability);
    }

    // A module whose settings hold no loop's value keeps its loads.
    [Fact]
    public void ADisabledHoldingStaysDisabled()
    {
        Optimizer(Settings with { LoopValueHolding = LoopValueHoldingPolicy.Disabled }).Optimize([1], EmissionFixtures.Options, false);

        Assert.Contains(LoopValueHoldingPolicy.Disabled, _capabilities.ArgumentsOf<IComponentCoreModuleOptimizer>());
    }

    [Fact]
    public void ACompileWithoutAnIntermediateFolderUsesTheTemporaryOne()
    {
        Optimizer().Optimize([1], EmissionFixtures.Options, false);

        Assert.Equal([Path.Combine(Path.GetTempPath(), "barebones.wasm")], _capabilities.ArgumentsOf<IComponentPackageWorkspaceFactory>());
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>("module", () => Optimizer().Optimize(null!, EmissionFixtures.Options, false));
        Assert.Throws<ArgumentNullException>("options", () => Optimizer().Optimize([1], null!, false));
    }

    private BarebonesModuleOptimizer Optimizer(WasmOptimizationSettings? settings = null) => new(
        _capabilities.Of<IWasmOptimizationSettingsResolver>(settings ?? Settings),
        _capabilities.Of<IComponentPackageWorkspaceFactory>(new ComponentPackageWorkspace(_capabilities.Of<IDirectoryDeleter>(), "work",
            Path.Combine("work", "linked.wasm"), Path.Combine("work", "embedded.wasm"), Path.Combine("work", "component-unstripped.wasm"),
            Path.Combine("work", "component.wasm"))),
        _capabilities.Of<IByteFileWriter>(),
        _capabilities.Of<IByteFileReader>(new byte[] { 9 }),
        _capabilities.Of<IComponentCoreModuleOptimizer>());
}
