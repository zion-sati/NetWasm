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
    private readonly ModuleCompilationResult _module = new([1], StageFixtures.Manifest, 64)
    {
        SlottedFunctions = [3],
        PatchContent = new([3], []) { From = "before" },
    };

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

        var outcome = Executor(new(full ? new([1], null!, null!, null!, 64) : null, _module), [8]).Execute(options);

        var request = Assert.IsType<FunctionSlotRequest>(Assert.Single(Assert.Single(_slotted)));
        Assert.Equal([1], request.Module);
        Assert.Equal([3], request.SlottedFunctions);
        var build = HotReloadBuild.Identify([1]);
        Assert.Equal([9, .. System.Text.Encoding.UTF8.GetBytes($"{Path.GetFileNameWithoutExtension(options.EntryAssemblyPath)} {build} ")],
            outcome.Module.ApplicationModule);
        // The patch is written from the module as it was before.
        Assert.Same(_module, Assert.Single(Assert.Single(_patched)));
        Assert.EndsWith($"{build} before", System.Text.Encoding.UTF8.GetString(outcome.Module.Patch!), StringComparison.Ordinal);
        Assert.Equal(8, outcome.Module.Patch![0]);
        Assert.Null(outcome.Module.RestartReason);
        Assert.Equal(new(Path.GetFileNameWithoutExtension(options.EntryAssemblyPath), build, "before"), outcome.Module.HotReloadBuild);
        Assert.Equal(full, outcome.Full is not null);
        if (full) Assert.Same(outcome.Module.ApplicationModule, outcome.Full!.ApplicationModule);
        Assert.Equal([1], _module.ApplicationModule);
    }

    [Fact]
    public void ABuildWithoutAPatchIsStillNamed()
    {
        var module = Executor(new(null, _module with { RestartReason = "gone" })).Execute(EmissionFixtures.Options with { HotReloadAssemblies = ["App"] }).Module;

        Assert.Null(module.Patch);
        Assert.Null(module.LoadPatch);
        Assert.Equal((HotReloadBuild.Identify([1]), null), (module.HotReloadBuild!.Id, module.HotReloadBuild.From));
        Assert.Equal("gone", module.RestartReason);
    }

    // An edit's build has the ID it was given, which the next edit goes on from.
    [Fact]
    public void AServedBuildKeepsItsId() => Assert.Equal("served", Executor(new(null, _module with { HotReloadId = "served" }))
        .Execute(EmissionFixtures.Options with { HotReloadAssemblies = ["App"] }).Module.HotReloadBuild!.Id);

    // The patch for a running program is from the build before, the one for a start from the base. No program starts from the
    // module itself, so it is left as it is.
    [Fact]
    public void ALoadPatchIsFromTheBase()
    {
        var module = Executor(new(null, _module with { BaseChanges = new("base", [], [], null) }), [8], [7])
            .Execute(EmissionFixtures.Options with { HotReloadAssemblies = ["App"] }).Module;

        Assert.Equal("base", module.LoadPatch!.Base);
        Assert.Equal(7, module.LoadPatch.Module[0]);
        Assert.EndsWith($"{HotReloadBuild.Identify([1])} base", System.Text.Encoding.UTF8.GetString(module.LoadPatch.Module), StringComparison.Ordinal);
        Assert.Equal("before", module.HotReloadBuild!.From);
        Assert.Same(_module.ApplicationModule, module.ApplicationModule);
        Assert.Empty(_slotted);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var executor = StageFixtures.Silent<ICompilationPipelineExecutor>();
        var slots = StageFixtures.Silent<IFunctionSlotWriter>();
        var patches = StageFixtures.Silent<IPatchBuilder>();
        var loads = StageFixtures.Silent<ILoadPatchBuilder>();
        var builds = StageFixtures.Silent<IHotReloadBuildWriter>();

        Assert.Throws<ArgumentNullException>("executor", () => new FunctionSlottingExecutor(null!, slots, patches, loads, builds));
        Assert.Throws<ArgumentNullException>("slots", () => new FunctionSlottingExecutor(executor, null!, patches, loads, builds));
        Assert.Throws<ArgumentNullException>("patches", () => new FunctionSlottingExecutor(executor, slots, null!, loads, builds));
        Assert.Throws<ArgumentNullException>("loadPatches", () => new FunctionSlottingExecutor(executor, slots, patches, null!, builds));
        Assert.Throws<ArgumentNullException>("builds", () => new FunctionSlottingExecutor(executor, slots, patches, loads, null!));
        Assert.Throws<ArgumentNullException>("options", () => new FunctionSlottingExecutor(executor, slots, patches, loads, builds).Execute(null!));
    }

    private FunctionSlottingExecutor Executor(CompilationOutcome outcome, byte[]? patch = null, byte[]? loadPatch = null) => new(
        StageFixtures.Recording<ICompilationPipelineExecutor>(_compiles, outcome),
        StageFixtures.Recording<IFunctionSlotWriter>(_slotted, new byte[] { 9 }),
        StageFixtures.Recording<IPatchBuilder>(_patched, patch),
        StageFixtures.Recording<ILoadPatchBuilder>([], loadPatch),
        new NamedBuilds());

    // Each module it is given, followed by which build it was told it is.
    private sealed class NamedBuilds : IHotReloadBuildWriter
    {
        public byte[] Write(byte[] bytes, HotReloadBuild build) =>
            [.. bytes, .. System.Text.Encoding.UTF8.GetBytes($"{build.Program} {build.Id} {build.From}")];
    }
}
