// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Splitting;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class CompilationAnalysisStage(
    IBarebonesProgramChecker barebones,
    IProgramAnalysisStage analysis,
    IImportParityChecker importParity,
    ICodeSplittingPartitioner splitting,
    ICompilerProgramDiagnosticArtifactWriter artifacts,
    ICompilerProgressReporter progress,
    ICompilationStageStarter stages,
    ICompilationRunCounter counter) : ICompilationAnalysisStage
{
    private readonly IBarebonesProgramChecker _barebones = barebones ?? throw new ArgumentNullException(nameof(barebones));
    private readonly IProgramAnalysisStage _analysis = analysis ?? throw new ArgumentNullException(nameof(analysis));
    private readonly IImportParityChecker _importParity =
        importParity ?? throw new ArgumentNullException(nameof(importParity));
    private readonly ICodeSplittingPartitioner _splitting = splitting ?? throw new ArgumentNullException(nameof(splitting));
    private readonly ICompilerProgramDiagnosticArtifactWriter _artifacts =
        artifacts ?? throw new ArgumentNullException(nameof(artifacts));
    private readonly ICompilerProgressReporter _progress = progress ?? throw new ArgumentNullException(nameof(progress));
    private readonly ICompilationStageStarter _stages = stages ?? throw new ArgumentNullException(nameof(stages));
    private readonly ICompilationRunCounter _counter = counter ?? throw new ArgumentNullException(nameof(counter));

    public AnalyzedCompilation Analyze(CompilationRun run, ProgramMetadata metadata, CompilationPreparation prepared)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(metadata);
        _stages.Start(run, "analysis", CompilerMetricStage.Analysis);
        // First, so that it names every site before a type that a later site alone needs is found missing.
        _barebones.Check(run, metadata);
        var program = _analysis.Analyze(run, metadata, prepared);
        if (run.Options.Barebones) program = program with { Barebones = true };
        if (!ReferenceEquals(program.Numbers, prepared.Numbers))
            program = program with { Numbers = prepared.Numbers };
        run.TypeDependencyPaths = program.TypeDependencyPaths;
        _importParity.Check(run, metadata, program);
        var partition = run.Options.CodeSplitting
            ? _splitting.Partition(metadata.Snapshot, prepared, program)
            : CodeSplittingPartition.Empty;
        _artifacts.WriteProgram(run.Options, metadata.Symbols, program);
        _counter.Count(run, "methods", program.Methods.Count);
        _counter.Count(run, "constructedMethods", program.ConstructedMethods.Count);
        _counter.Count(run, "types", program.Types.Count);
        _counter.Count(run, "fields", program.Fields.Count);
        _progress.Report(CompilerProgressStage.Analysis);
        return new(program, partition);
    }
}
