// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Splitting;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class CompilationEmissionStage(
    ICompilationEmissionBuilder emission,
    IEarlyCutoffVerifier cutoffs,
    ICodeSplittingModuleCutter moduleCutter,
    IEmittedModuleFinisher finisher,
    ICompilerProgressReporter progress,
    ICompilationStageStarter stages,
    ICompilationRunCounter counter) : ICompilationEmissionStage
{
    private readonly ICompilationEmissionBuilder _emission = emission ?? throw new ArgumentNullException(nameof(emission));
    private readonly IEarlyCutoffVerifier _cutoffs = cutoffs ?? throw new ArgumentNullException(nameof(cutoffs));
    private readonly ICodeSplittingModuleCutter _moduleCutter =
        moduleCutter ?? throw new ArgumentNullException(nameof(moduleCutter));
    private readonly IEmittedModuleFinisher _finisher = finisher ?? throw new ArgumentNullException(nameof(finisher));
    private readonly ICompilerProgressReporter _progress = progress ?? throw new ArgumentNullException(nameof(progress));
    private readonly ICompilationStageStarter _stages = stages ?? throw new ArgumentNullException(nameof(stages));
    private readonly ICompilationRunCounter _counter = counter ?? throw new ArgumentNullException(nameof(counter));

    public EmittedCompilation Emit(CompilationRun run, ProgramMetadata metadata, CompilationPreparation prepared, AnalyzedCompilation analyzed,
        CompilationLayouts layouts, CompiledUnitState? units, EarlyCutoffEmission? cutoff)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(analyzed);
        _stages.Start(run, "emission", CompilerMetricStage.LoweringAndEmission);
        var emitted = _emission.Emit(metadata.Snapshot, prepared, new CompilationAnalysis(analyzed.Program), layouts, run.Options, units);
        _counter.Count(run, "moduleBytes", emitted.Result.Module.Length);
        _cutoffs.Verify(run.Options, cutoff, emitted.Result.Module);
        var applicationModule = emitted.Result.Module;
        var pieces = ImmutableArray<CodeSplittingPiece>.Empty;
        if (!analyzed.Partition.Pieces.IsEmpty)
        {
            run.Stage = "code splitting";
            (applicationModule, pieces) = _moduleCutter.Cut(analyzed.Partition, emitted.Result, metadata.Snapshot, metadata.Symbols);
        }
        applicationModule = _finisher.Finish(run, emitted.Result, applicationModule);
        _progress.Report(CompilerProgressStage.Emission);
        return new(emitted, applicationModule, pieces);
    }
}
