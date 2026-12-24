// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class EmittedProgramReportStage(
    ICompilationComplexityStage complexity,
    ICompilerEmissionDiagnosticArtifactWriter emissionArtifacts,
    ICompilationDiagnosticTraceStage diagnosticTrace,
    ICompilerProgressReporter progress,
    ICompilationStageStarter stages) : IEmittedProgramReportStage
{
    private readonly ICompilationComplexityStage _complexity =
        complexity ?? throw new ArgumentNullException(nameof(complexity));
    private readonly ICompilerEmissionDiagnosticArtifactWriter _emissionArtifacts =
        emissionArtifacts ?? throw new ArgumentNullException(nameof(emissionArtifacts));
    private readonly ICompilationDiagnosticTraceStage _diagnosticTrace =
        diagnosticTrace ?? throw new ArgumentNullException(nameof(diagnosticTrace));
    private readonly ICompilerProgressReporter _progress = progress ?? throw new ArgumentNullException(nameof(progress));
    private readonly ICompilationStageStarter _stages = stages ?? throw new ArgumentNullException(nameof(stages));

    public void Write(CompilationRun run, MetadataCompilationSnapshot metadata, ReachableProgram program, CompilationEmission emitted,
        CompilationLayouts layouts, MethodDefinitionModel? entryPoint)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(emitted);
        _stages.Start(run, "complexity", CompilerMetricStage.Complexity);
        _complexity.Write(run.Options, metadata, program, emitted.Lowering, emitted.Result.ManagedMethodMetrics);
        _progress.Report(CompilerProgressStage.Complexity);
        _stages.Start(run, "validation", CompilerMetricStage.ValidationAndDiagnostics);
        _emissionArtifacts.WriteEmission(run.Options, emitted.Result.Module);
        _progress.Report(CompilerProgressStage.Validation);
        if (run.Options.DiagnosticTracePath is not { } trace)
            return;
        _diagnosticTrace.Write(trace, metadata, program, emitted.Lowering, layouts, entryPoint, run.Options.Target,
            emitted.Result.StaticDataEnd);
    }
}
