// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Splitting;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class CompilationEmissionStageTests
{
    private readonly List<object?[]> _verified = [];
    private readonly List<object?[]> _cuts = [];
    private readonly List<object?[]> _linked = [];
    private readonly List<object?[]> _optimized = [];

    [Fact]
    public void AWholeProgramsModuleIsWhatEmissionMade()
    {
        var run = StageFixtures.Run();

        var emitted = Emit(run, CodeSplittingPartition.Empty);

        Assert.Same(StageFixtures.Emission, emitted.Emission);
        Assert.Same(StageFixtures.Emission.Result.Module, emitted.ApplicationModule);
        Assert.Empty(emitted.Pieces);
        Assert.Empty(_cuts);
        Assert.Empty(_linked);
        Assert.Empty(_optimized);
        Assert.Equal("emission", run.Stage);
        Assert.Same(StageFixtures.Emission.Result.Module, Assert.Single(_verified)[2]);
    }

    [Fact]
    public void ASplitProgramsModuleIsCutByItsPartition()
    {
        var run = StageFixtures.Run();
        var partition = new CodeSplittingPartition([new("piece", [], [])], default);

        var emitted = Emit(run, partition);

        Assert.Equal([1], emitted.ApplicationModule);
        Assert.Equal("piece", Assert.Single(emitted.Pieces).Name);
        Assert.Same(partition, Assert.Single(_cuts)[0]);
        Assert.Equal("code splitting", run.Stage);
    }

    // Nothing links a barebones module later, so the compile optimizes it itself.
    [Fact]
    public void ABarebonesModuleIsOptimized()
    {
        var run = StageFixtures.Run(EmissionFixtures.Options with { Barebones = true });

        var emitted = Emit(run, CodeSplittingPartition.Empty);

        Assert.Equal([7], emitted.ApplicationModule);
        Assert.Equal([StageFixtures.Emission.Result, run.Options], Assert.Single(_linked));
        Assert.Equal([new byte[] { 5 }, run.Options], Assert.Single(_optimized));
        Assert.Equal("barebones optimization", run.Stage);
    }

    private EmittedCompilation Emit(CompilationRun run, CodeSplittingPartition partition) => new CompilationEmissionStage(
        EmissionFixtures.Fake<ICompilationEmissionBuilder>((_, _) => StageFixtures.Emission),
        StageFixtures.Recording<IEarlyCutoffVerifier>(_verified),
        StageFixtures.Recording<ICodeSplittingModuleCutter>(_cuts,
            (new byte[] { 1 }, ImmutableArray.Create(new CodeSplittingPiece("piece", 1, [2], 1)))),
        StageFixtures.Recording<IBarebonesLibraryLinker>(_linked, new byte[] { 5 }),
        StageFixtures.Recording<IBarebonesModuleOptimizer>(_optimized, new byte[] { 7 }),
        StageFixtures.Progress(),
        new CompilationStageStarter(),
        new CompilationRunCounter()).Emit(run, StageFixtures.Metadata, StageFixtures.Prepared, new(StageFixtures.Program, partition),
        StageFixtures.Layouts, null, null);
}
