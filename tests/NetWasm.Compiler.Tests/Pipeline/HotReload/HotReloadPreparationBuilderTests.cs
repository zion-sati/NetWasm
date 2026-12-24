// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class HotReloadPreparationBuilderTests
{
    private readonly List<object?[]> _prepared = [];
    private readonly List<object?[]> _validated = [];

    [Fact]
    public void AnotherBuildIsPreparedAsItWas()
    {
        Assert.Same(StageFixtures.Prepared, Builder().Prepare(EmissionFixtures.Snapshot, EmissionFixtures.Options));

        Assert.Same(EmissionFixtures.Options, Assert.Single(_prepared)[1]);
        Assert.Empty(_validated);
    }

    // The build's own overrides stay. A verified build's edits add nothing, since its patched module has to equal a full
    // compile's.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void AHotReloadBuildIsValidatedAndLeavesItsTypesOpen(bool overrides, bool verifies)
    {
        var options = EmissionFixtures.Options with
        {
            HotReloadAssemblies = ["App"],
            OptimizationOverrides = overrides ? new(LowMemoryUnused: true) : null,
            VerifyCompiledUnits = verifies,
        };

        var prepared = Builder().Prepare(EmissionFixtures.Snapshot, options);

        Assert.Equal([EmissionFixtures.Snapshot, options], Assert.Single(_validated));
        Assert.Same(StageFixtures.Prepared, prepared);
        var given = Assert.IsType<CompilerOptions>(Assert.Single(_prepared)[1]).OptimizationOverrides!;
        Assert.Equal(["App"], given.PatchableAssemblies!.Names);
        Assert.Equal(new WasmOptimizationOverrides(LowMemoryUnused: overrides ? true : null, ProgramTypes: ProgramTypesPolicy.Open,
                PatchAppends: verifies ? PatchAppendPolicy.Nothing : PatchAppendPolicy.Missing),
            given with { PatchableAssemblies = null });
    }

    // What cannot be built is refused before it is prepared.
    [Fact]
    public void ARefusedBuildIsNotPrepared()
    {
        var builder = new HotReloadPreparationBuilder(
            StageFixtures.Recording<ICompilationPreparationBuilder>(_prepared, StageFixtures.Prepared),
            EmissionFixtures.Fake<IHotReloadRequestValidator>((_, _) => throw new InvalidOperationException("refused")));

        Assert.Throws<InvalidOperationException>(() =>
            builder.Prepare(EmissionFixtures.Snapshot, EmissionFixtures.Options with { HotReloadAssemblies = ["App"] }));
        Assert.Empty(_prepared);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("inner", () => new HotReloadPreparationBuilder(null!, StageFixtures.Silent<IHotReloadRequestValidator>()));
        Assert.Throws<ArgumentNullException>("requests", () => new HotReloadPreparationBuilder(StageFixtures.Silent<ICompilationPreparationBuilder>(), null!));
        Assert.Throws<ArgumentNullException>("options", () => Builder().Prepare(EmissionFixtures.Snapshot, null!));
    }

    private HotReloadPreparationBuilder Builder() => new(
        StageFixtures.Recording<ICompilationPreparationBuilder>(_prepared, StageFixtures.Prepared),
        StageFixtures.Recording<IHotReloadRequestValidator>(_validated));
}
