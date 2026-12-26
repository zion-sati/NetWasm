// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Barebones;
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
        var barebones = new List<object?[]>();
        var run = StageFixtures.Run(EmissionFixtures.Options with { CodeSplitting = splitting });

        var analyzed = new CompilationAnalysisStage(
            StageFixtures.Recording<IBarebonesProgramChecker>(barebones),
            EmissionFixtures.Fake<ICompilationAnalysisBuilder>((_, _) => new CompilationAnalysis(StageFixtures.Program)),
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
        Assert.Equal([run, StageFixtures.Metadata], Assert.Single(barebones));
        Assert.Same(StageFixtures.Program.TypeDependencyPaths, run.TypeDependencyPaths);
        Assert.Equal("analysis", run.Stage);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABarebonesCompilesProgramKnowsIt(bool barebones)
    {
        var analyzed = new CompilationAnalysisStage(
            StageFixtures.Silent<IBarebonesProgramChecker>(),
            EmissionFixtures.Fake<ICompilationAnalysisBuilder>((_, _) => new CompilationAnalysis(StageFixtures.Program)),
            StageFixtures.Silent<IImportParityChecker>(),
            StageFixtures.Silent<ICodeSplittingPartitioner>(),
            StageFixtures.Silent<ICompilerProgramDiagnosticArtifactWriter>(),
            StageFixtures.Progress(),
            new CompilationStageStarter(),
            new CompilationRunCounter()).Analyze(StageFixtures.Run(EmissionFixtures.Options with { Barebones = barebones }),
            StageFixtures.Metadata, StageFixtures.Prepared);

        Assert.Equal(barebones, analyzed.Program.Barebones);
    }

    // An edit's program gets the numbers the running one has, which its layout and emission keep.
    [Fact]
    public void AProgramHasThePreparationsNumbers()
    {
        var numbers = new ProgramNumbers { NextFunction = 3 };

        var analyzed = new CompilationAnalysisStage(
            StageFixtures.Silent<IBarebonesProgramChecker>(),
            EmissionFixtures.Fake<ICompilationAnalysisBuilder>((_, _) => new CompilationAnalysis(StageFixtures.Program)),
            StageFixtures.Silent<IImportParityChecker>(),
            StageFixtures.Silent<ICodeSplittingPartitioner>(),
            StageFixtures.Silent<ICompilerProgramDiagnosticArtifactWriter>(),
            StageFixtures.Progress(),
            new CompilationStageStarter(),
            new CompilationRunCounter()).Analyze(StageFixtures.Run(), StageFixtures.Metadata,
            StageFixtures.Prepared with { Numbers = numbers });

        Assert.Same(numbers, analyzed.Program.Numbers);
    }

    // A program that may not be compiled fails before its own analysis, which could fail first at one of its sites.
    [Fact]
    public void ABarebonesProgramIsCheckedBeforeItIsAnalyzed()
    {
        var analyzed = new List<object?[]>();
        var stage = new CompilationAnalysisStage(
            EmissionFixtures.Fake<IBarebonesProgramChecker>((_, _) => throw new InvalidOperationException("checked")),
            StageFixtures.Recording<ICompilationAnalysisBuilder>(analyzed),
            StageFixtures.Silent<IImportParityChecker>(),
            StageFixtures.Silent<ICodeSplittingPartitioner>(),
            StageFixtures.Silent<ICompilerProgramDiagnosticArtifactWriter>(),
            StageFixtures.Progress(),
            new CompilationStageStarter(),
            new CompilationRunCounter());

        Assert.Throws<InvalidOperationException>(() =>
            stage.Analyze(StageFixtures.Run(), StageFixtures.Metadata, StageFixtures.Prepared));

        Assert.Empty(analyzed);
    }
}
