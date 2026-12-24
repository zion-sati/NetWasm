// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class FunctionSlottingExecutorTests
{
    private readonly List<object?[]> _compiles = [];
    private readonly List<object?[]> _slotted = [];
    private readonly List<object?[]> _patched = [];
    private readonly ModuleCompilationResult _module = new([1], StageFixtures.Manifest, 64) { SlottedFunctions = [3] };

    [Fact]
    public void AnotherBuildsResultIsLeftAlone()
    {
        var outcome = new CompilationOutcome(null, _module);

        Assert.Same(outcome, Executor(outcome).Execute(EmissionFixtures.Options, serveFromLastCompile: true));

        Assert.Equal([EmissionFixtures.Options, true], Assert.Single(_compiles));
        Assert.Empty(_slotted);
        Assert.Empty(_patched);
    }

    // The table is written once, from the functions the compile found, for a result in full and for a module alone.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AHotReloadBuildsModuleIsGivenItsTable(bool full)
    {
        var options = EmissionFixtures.Options with { HotReloadAssemblies = ["App"] };

        var outcome = Executor(new(full ? new([1], null!, null!, null!, 64) : null, _module)).Execute(options);

        var request = Assert.IsType<FunctionSlotRequest>(Assert.Single(Assert.Single(_slotted)));
        Assert.Equal([1], request.Module);
        Assert.Equal([3], request.SlottedFunctions);
        Assert.Equal([9], outcome.Module.ApplicationModule);
        // The patch is written from the module as it was before.
        Assert.Same(_module, Assert.Single(Assert.Single(_patched)));
        Assert.Equal([8], outcome.Module.Patch);
        Assert.Equal(full, outcome.Full is not null);
        if (full) Assert.Equal([9], outcome.Full!.ApplicationModule);
        Assert.Equal([1], _module.ApplicationModule);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var executor = StageFixtures.Silent<ICompilationPipelineExecutor>();
        var slots = StageFixtures.Silent<IFunctionSlotWriter>();
        var patches = StageFixtures.Silent<IPatchBuilder>();

        Assert.Throws<ArgumentNullException>("executor", () => new FunctionSlottingExecutor(null!, slots, patches));
        Assert.Throws<ArgumentNullException>("slots", () => new FunctionSlottingExecutor(executor, null!, patches));
        Assert.Throws<ArgumentNullException>("patches", () => new FunctionSlottingExecutor(executor, slots, null!));
        Assert.Throws<ArgumentNullException>("options", () => new FunctionSlottingExecutor(executor, slots, patches).Execute(null!));
    }

    private FunctionSlottingExecutor Executor(CompilationOutcome outcome) => new(
        StageFixtures.Recording<ICompilationPipelineExecutor>(_compiles, outcome),
        StageFixtures.Recording<IFunctionSlotWriter>(_slotted, new byte[] { 9 }),
        StageFixtures.Recording<IPatchBuilder>(_patched, new byte[] { 8 }));
}
