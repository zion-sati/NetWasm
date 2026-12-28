// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Validation;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline;

internal sealed class CompilationEmissionBuilder(
    IProgramMetadataServicesFactory metadataServices,
    IProgramLowerer lowerer,
    IProgramEmitterFactory emitters,
    IEmissionRequestBuilder requests,
    ISidecarPlanner sidecars,
    IWasmEmissionInvariantValidator invariants,
    IModulePlacerFactory placers,
    IProgramNumbersReader numbers,
    IEmittedUnitCommitter unitCommitter,
    IAnalysisStepRecorder steps) : ICompilationEmissionBuilder
{
    private readonly IProgramMetadataServicesFactory _metadataServices =
        metadataServices ?? throw new ArgumentNullException(nameof(metadataServices));
    private readonly IProgramLowerer _lowerer = lowerer ?? throw new ArgumentNullException(nameof(lowerer));
    private readonly IProgramEmitterFactory _emitters = emitters ?? throw new ArgumentNullException(nameof(emitters));
    private readonly IEmissionRequestBuilder _requests = requests ?? throw new ArgumentNullException(nameof(requests));
    private readonly ISidecarPlanner _sidecars = sidecars ?? throw new ArgumentNullException(nameof(sidecars));
    private readonly IWasmEmissionInvariantValidator _invariants =
        invariants ?? throw new ArgumentNullException(nameof(invariants));
    private readonly IModulePlacerFactory _placers = placers ?? throw new ArgumentNullException(nameof(placers));
    private readonly IProgramNumbersReader _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
    private readonly IEmittedUnitCommitter _unitCommitter =
        unitCommitter ?? throw new ArgumentNullException(nameof(unitCommitter));
    private readonly IAnalysisStepRecorder _steps = steps ?? throw new ArgumentNullException(nameof(steps));

    public CompilationEmission Emit(
        MetadataCompilationSnapshot metadata,
        CompilationPreparation preparation,
        CompilationAnalysis analysis,
        CompilationLayouts layouts,
        CompilerOptions options,
        CompiledUnitState? units = null)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(layouts);
        ArgumentNullException.ThrowIfNull(options);
        var program = analysis.Program;
        var services = _metadataServices.Create(metadata, preparation.OptimizationSettings.RelaxedSimd);
        var lowering = _lowerer.Lower(program, preparation, options, units, services.Symbols);
        var emitter = _emitters.Create(services, layouts.Snapshot);
        var request = _requests.Build(metadata, preparation, program, layouts.Snapshot, options, lowering, units);
        var planned = _sidecars.Plan(metadata, services, program, layouts.Snapshot, options);
        var emission = _steps.Record("emission module", () => emitter.Emit(request with { Sidecars = planned.Request }));
        _steps.Record("emission invariants", () => _invariants.Validate(emission.Module, options.Target));
        var placed = _steps.Record("emission placement", () => _placers.Create(preparation.Running).Place(emission, layouts.Snapshot, units,
            preparation.TypeNameReceiver is { } receiver ? new(receiver, planned.TypeSymbols.Symbols) : null));
        var numbers = _numbers.Read(placed.Emission, layouts.Snapshot, program.Numbers);
        _unitCommitter.Commit(units, placed.Emission.Module, layouts.Snapshot, program, numbers, services);
        return new CompilationEmission(lowering, planned.TypeSymbols, planned.Request.LoadTypeSymbols, placed, numbers, services.Intrinsics);
    }
}
