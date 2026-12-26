// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.Stages;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class ProgramAnalysisStage(
    IKeptProgramAnalyzer kept,
    ICompilationAnalysisBuilder whole,
    IKeptProgramVerifier verifier,
    IProgramMetadataServicesFactory metadataServices) : IProgramAnalysisStage
{
    private readonly IKeptProgramAnalyzer _kept = kept ?? throw new ArgumentNullException(nameof(kept));
    private readonly ICompilationAnalysisBuilder _whole = whole ?? throw new ArgumentNullException(nameof(whole));
    private readonly IKeptProgramVerifier _verifier = verifier ?? throw new ArgumentNullException(nameof(verifier));
    private readonly IProgramMetadataServicesFactory _metadataServices = metadataServices ?? throw new ArgumentNullException(nameof(metadataServices));

    public ReachableProgram Analyze(CompilationRun run, ProgramMetadata metadata, CompilationPreparation prepared)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(prepared);
        if (metadata.Inputs is not { } inputs || run.AnalyzesEveryMethod) return _whole.Analyze(metadata.Snapshot, prepared).Program;
        run.StartsFromKeptProgram = true;
        var started = _kept.Analyze(new(run.Options, metadata.Snapshot, prepared, inputs)).Holds(out var program, out var obstacle);
        run.AnalysisAccount = started ? "analysis: from the last compile's program\n" : $"analysis: every method ({obstacle})\n";
        if (started && !run.Options.VerifyCompiledUnits) return program!;
        run.StartsFromKeptProgram = false;
        var analyzed = _whole.Analyze(metadata.Snapshot, prepared).Program;
        if (started) _verifier.Verify(program!, analyzed, _metadataServices.Create(metadata.Snapshot, prepared.OptimizationSettings.RelaxedSimd).Intrinsics);
        return analyzed;
    }
}
