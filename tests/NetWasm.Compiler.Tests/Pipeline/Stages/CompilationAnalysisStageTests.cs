// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Splitting;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class CompilationAnalysisStageTests
{
    // Only a split compile is partitioned.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASplitCompilesProgramIsPartitioned(bool splitting)
    {
        var partition = new CodeSplittingPartition([new("piece", [], [])], default);
        var partitioned = new List<object?[]>();
        var checks = new List<object?[]>();
        var run = StageFixtures.Run(EmissionFixtures.Options with { CodeSplitting = splitting });

        var analyzed = new CompilationAnalysisStage(
            EmissionFixtures.Fake<IProgramAnalysisStage>((_, _) => StageFixtures.Program),
            StageFixtures.Recording<IImportParityChecker>(checks),
            StageFixtures.Recording<ICodeSplittingPartitioner>(partitioned, partition),
            StageFixtures.Silent<ICompilerProgramDiagnosticArtifactWriter>(),
            StageFixtures.Progress(),
            new CompilationStageStarter(),
            new CompilationRunCounter()).Analyze(run, StageFixtures.Metadata, StageFixtures.Prepared);

        Assert.Same(StageFixtures.Program, analyzed.Program);
        Assert.Same(splitting ? partition : CodeSplittingPartition.Empty, analyzed.Partition);
        Assert.Equal(splitting ? 1 : 0, partitioned.Count);
        Assert.Same(StageFixtures.Program, Assert.Single(checks)[2]);
        Assert.Same(StageFixtures.Program.TypeDependencyPaths, run.TypeDependencyPaths);
        Assert.Equal("analysis", run.Stage);
    }

    // An edit's program gets the numbers the running one has, which its layout and emission keep.
    [Fact]
    public void AProgramHasThePreparationsNumbers()
    {
        var numbers = new ProgramNumbers { NextFunction = 3 };

        var analyzed = new CompilationAnalysisStage(
            EmissionFixtures.Fake<IProgramAnalysisStage>((_, _) => StageFixtures.Program),
            StageFixtures.Silent<IImportParityChecker>(),
            StageFixtures.Silent<ICodeSplittingPartitioner>(),
            StageFixtures.Silent<ICompilerProgramDiagnosticArtifactWriter>(),
            StageFixtures.Progress(),
            new CompilationStageStarter(),
            new CompilationRunCounter()).Analyze(StageFixtures.Run(), StageFixtures.Metadata,
            StageFixtures.Prepared with { Numbers = numbers });

        Assert.Same(numbers, analyzed.Program.Numbers);
    }
}
