// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Splitting;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class CompilationEntryStage(
    ICodeSplittingHostValidator splittingHosts,
    ICompilationPreparationBuilder preparation,
    ICompilerEntryDiagnosticArtifactWriter artifacts,
    ICompilerProgressReporter progress,
    ICompilationStageStarter stages,
    ICompilationRunCounter counter) : ICompilationEntryStage
{
    private readonly ICodeSplittingHostValidator _splittingHosts =
        splittingHosts ?? throw new ArgumentNullException(nameof(splittingHosts));
    private readonly ICompilationPreparationBuilder _preparation =
        preparation ?? throw new ArgumentNullException(nameof(preparation));
    private readonly ICompilerEntryDiagnosticArtifactWriter _artifacts =
        artifacts ?? throw new ArgumentNullException(nameof(artifacts));
    private readonly ICompilerProgressReporter _progress = progress ?? throw new ArgumentNullException(nameof(progress));
    private readonly ICompilationStageStarter _stages = stages ?? throw new ArgumentNullException(nameof(stages));
    private readonly ICompilationRunCounter _counter = counter ?? throw new ArgumentNullException(nameof(counter));

    public CompilationPreparation Prepare(CompilationRun run, ProgramMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(metadata);
        _stages.Start(run, "entry", CompilerMetricStage.Preparation);
        _splittingHosts.Validate(run.Options);
        var prepared = _preparation.Prepare(metadata.Snapshot, run.Options);
        _artifacts.WriteEntry(run.Options, metadata.Symbols, prepared.Entry);
        _counter.Count(run, "exports", prepared.Exports.Length);
        _progress.Report(CompilerProgressStage.Entry);
        return prepared;
    }
}
