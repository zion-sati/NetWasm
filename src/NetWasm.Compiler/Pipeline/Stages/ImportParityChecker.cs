// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.Pipeline.Stages;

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
        if (!options.VerifyImportParity ||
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
                // The reference analysis writes no diagnostics of its own over the compile's.
                DiagnosticTracePath = null,
                DiagnosticLogPath = null,
            }));
        _importParity.Verify(program, reference.Program, metadata.Symbols);
        run.Stage = stage;
    }
}
