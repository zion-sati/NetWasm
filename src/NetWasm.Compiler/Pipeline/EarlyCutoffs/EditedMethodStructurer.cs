// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Validation;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedMethodStructurer(
    IWasmMethodProgramBuilder programs,
    IStructuredProgramInvariantValidator invariants) : IEditedMethodStructurer
{
    private readonly IWasmMethodProgramBuilder _programs = programs ?? throw new ArgumentNullException(nameof(programs));
    private readonly IStructuredProgramInvariantValidator _invariants = invariants ?? throw new ArgumentNullException(nameof(invariants));

    public WasmMethodLoweringResult Structure(EditedMethods analyzed, CompilationPreparation preparation, ISymbolFormatter symbols)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(preparation);
        var bodies = analyzed.Methods.ToDictionary(method => method.Method.Definition.Key, method => method.Body);
        var lowering = _programs.Build(bodies, ImmutableDictionary<string, ManagedMethodBody>.Empty,
            preparation.OptimizationSettings.BranchPrefixDuplication, preparation.OptimizationSettings.DispatcherElimination);
        _invariants.Validate(symbols, lowering);
        return lowering;
    }
}
