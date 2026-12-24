// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Validation;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal sealed class ProgramLowerer(
    IMethodOutlineProviderFactory outlines,
    IWasmMethodProgramBuilder methodProgram,
    IStructuredProgramInvariantValidator structuredInvariants,
    IAnalysisStepRecorder steps) : IProgramLowerer
{
    private readonly IMethodOutlineProviderFactory _outlines =
        outlines ?? throw new ArgumentNullException(nameof(outlines));
    private readonly IWasmMethodProgramBuilder _methodProgram =
        methodProgram ?? throw new ArgumentNullException(nameof(methodProgram));
    private readonly IStructuredProgramInvariantValidator _structuredInvariants =
        structuredInvariants ?? throw new ArgumentNullException(nameof(structuredInvariants));
    private readonly IAnalysisStepRecorder _steps = steps ?? throw new ArgumentNullException(nameof(steps));

    public WasmMethodLoweringResult Lower(ReachableProgram program, CompilationPreparation preparation, CompilerOptions options,
        CompiledUnitState? units, ISymbolFormatter symbols)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(options);
        var settings = preparation.OptimizationSettings;
        // Methods whose units will be reused are not structured; diagnostics need every
        // method's structure.
        var reused = units is null || options.DiagnosticTracePath is not null
            ? null
            : _steps.Record("emission outlines", () => _outlines.Create(units, program.Methods,
                program.RootMaps, program.ConstructedRootMaps, settings.BranchPrefixDuplication, settings.DispatcherElimination));
        var lowering = _steps.Record("emission lowering", () => _methodProgram.Build(
            program.Methods,
            program.ConstructedMethods,
            settings.BranchPrefixDuplication,
            settings.DispatcherElimination,
            reused));
        _steps.Record("emission structured invariants", () => _structuredInvariants.Validate(symbols, lowering));
        return lowering;
    }
}
