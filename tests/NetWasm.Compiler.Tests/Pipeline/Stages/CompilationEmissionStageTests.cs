// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Splitting;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class CompilationEmissionStageTests
{
    private readonly List<object?[]> _verified = [];
    private readonly List<object?[]> _cuts = [];

    [Fact]
    public void AWholeProgramsModuleIsWhatEmissionMade()
    {
        var run = StageFixtures.Run();

        var emitted = Emit(run, CodeSplittingPartition.Empty);

        Assert.Same(StageFixtures.Emission, emitted.Emission);
        Assert.Same(StageFixtures.Emission.Result.Module, emitted.ApplicationModule);
        Assert.Empty(emitted.Pieces);
        Assert.Empty(_cuts);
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

    private EmittedCompilation Emit(CompilationRun run, CodeSplittingPartition partition) => new CompilationEmissionStage(
        EmissionFixtures.Fake<ICompilationEmissionBuilder>((_, _) => StageFixtures.Emission),
        StageFixtures.Recording<IEarlyCutoffVerifier>(_verified),
        StageFixtures.Recording<ICodeSplittingModuleCutter>(_cuts,
            (new byte[] { 1 }, ImmutableArray.Create(new CodeSplittingPiece("piece", 1, [2], 1)))),
        StageFixtures.Progress(),
        new CompilationStageStarter(),
        new CompilationRunCounter()).Emit(run, StageFixtures.Metadata, StageFixtures.Prepared, new(StageFixtures.Program, partition),
        StageFixtures.Layouts, null, null);
}
