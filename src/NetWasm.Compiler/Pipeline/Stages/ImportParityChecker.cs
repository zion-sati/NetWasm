// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.Pipeline.Stages;

// The reference is the speed mode's program without the folds that decide a branch from what other methods pass, return
// or store: where they prove a guard constant (RuntimeHelpers.TryEnsureSufficientExecutionStack is always true), or that
// no value takes a branch, they drop a path the development mode keeps, with the host imports only it reaches. Every
// virtual call is still dispatched by which receivers reach it, so a call the development mode dispatches too widely
// shows.
internal sealed class ImportParityChecker(
    ICompilationPreparationBuilder preparation,
    ICompilationAnalysisBuilder analysis,
    IImportParityVerifier importParity,
    IManagedOptimizationModeResolver optimizationModes) : IImportParityChecker
{
    private readonly ICompilationPreparationBuilder _preparation =
        preparation ?? throw new ArgumentNullException(nameof(preparation));
    private readonly ICompilationAnalysisBuilder _analysis = analysis ?? throw new ArgumentNullException(nameof(analysis));
    private readonly IImportParityVerifier _importParity =
        importParity ?? throw new ArgumentNullException(nameof(importParity));
    private readonly IManagedOptimizationModeResolver _optimizationModes =
        optimizationModes ?? throw new ArgumentNullException(nameof(optimizationModes));

    public void Check(CompilationRun run, ProgramMetadata metadata, ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(metadata);
        var options = run.Options;
        // A hot-reload build keeps code no type runs yet, whose imports O1 drops.
        if (!options.VerifyImportParity || !options.HotReloadAssemblies.IsEmpty ||
            _optimizationModes.Resolve(options.Optimization) != ManagedOptimizationMode.Development)
        {
            return;
        }
        var stage = run.Stage;
        run.Stage = "import parity";
        var reference = _analysis.Analyze(metadata.Snapshot,
            _preparation.Prepare(metadata.Snapshot, options with
            {
                Optimization = FinalWasmOptimization.O1,
                OptimizationOverrides = (options.OptimizationOverrides ?? new WasmOptimizationOverrides()) with
                {
                    ManagedMethodInlining = ManagedMethodInlining.Disabled,
                    ConstantArgumentPropagation = ManagedConstantArgumentPropagation.Disabled,
                    ConstantCallFolding = ManagedConstantCallFolding.Disabled,
                    StaticArrayPopulationElimination = ManagedStaticArrayPopulationElimination.Disabled,
                    KnownArgumentSpecialization = ManagedKnownArgumentSpecialization.Disabled,
                    UntakenBranchElimination = ManagedUntakenBranchElimination.Disabled,
                },
                // The reference analysis writes no diagnostics of its own over the compile's.
                DiagnosticTracePath = null,
                DiagnosticLogPath = null,
            }));
        _importParity.Verify(program, reference.Program, metadata.Symbols);
        run.Stage = stage;
    }
}
