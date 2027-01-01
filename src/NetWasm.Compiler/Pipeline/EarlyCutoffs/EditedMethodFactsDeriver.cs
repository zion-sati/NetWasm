// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedMethodFactsDeriver(
    ICreatedArrayObstacleFinder createdArrays,
    IMarshalledTypeObstacleFinder marshalledTypes,
    IHeldTypeQueryObstacleFinder heldTypes,
    IFirstDelegateObstacleFinder firstDelegates,
    IContributionObstacleFinder contributions,
    IFoldedReadObstacleFinder foldedReads,
    IEvaluatedMethodObstacleFinder evaluations,
    IModuleImportObstacleFinder moduleImports,
    IWarningObstacleFinder warnings,
    IEditedFlowCallPairer flowCalls,
    IEditedByRefEffectsReader byRefEffects) : IEditedMethodFactsDeriver
{
    private readonly ICreatedArrayObstacleFinder _createdArrays = createdArrays ?? throw new ArgumentNullException(nameof(createdArrays));
    private readonly IMarshalledTypeObstacleFinder _marshalledTypes = marshalledTypes ?? throw new ArgumentNullException(nameof(marshalledTypes));
    private readonly IHeldTypeQueryObstacleFinder _heldTypes = heldTypes ?? throw new ArgumentNullException(nameof(heldTypes));
    private readonly IFirstDelegateObstacleFinder _firstDelegates = firstDelegates ?? throw new ArgumentNullException(nameof(firstDelegates));
    private readonly IContributionObstacleFinder _contributions = contributions ?? throw new ArgumentNullException(nameof(contributions));
    private readonly IFoldedReadObstacleFinder _foldedReads = foldedReads ?? throw new ArgumentNullException(nameof(foldedReads));
    private readonly IEvaluatedMethodObstacleFinder _evaluations = evaluations ?? throw new ArgumentNullException(nameof(evaluations));
    private readonly IModuleImportObstacleFinder _moduleImports = moduleImports ?? throw new ArgumentNullException(nameof(moduleImports));
    private readonly IWarningObstacleFinder _warnings = warnings ?? throw new ArgumentNullException(nameof(warnings));
    private readonly IEditedFlowCallPairer _flowCalls = flowCalls ?? throw new ArgumentNullException(nameof(flowCalls));
    private readonly IEditedByRefEffectsReader _byRefEffects = byRefEffects ?? throw new ArgumentNullException(nameof(byRefEffects));

    public CutoffFinding<EditedMethodFacts> Derive(EarlyCutoffRequest request, KeptCompilation kept, WrittenMethods written,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(written);
        var program = kept.Plans.Program;
        var analyzed = written.Analyzed;
        if ((_contributions.Find(written, program, request.Inputs, metadata) ??
            _firstDelegates.Find(analyzed, kept.Plans.RuntimeObjects, metadata) ??
            _createdArrays.Find(analyzed, program, request, metadata) ?? _marshalledTypes.Find(analyzed, kept, metadata) ?? _foldedReads.Find(analyzed, program.FieldWrites, metadata) ??
            _heldTypes.Find(analyzed, request, metadata) ??
            _evaluations.Find(analyzed, program.EvaluatedMethods) ?? _moduleImports.Find(analyzed, kept.Facts.ModuleNamingMethods) ??
            _warnings.Find(analyzed, kept.Facts.Warnings, request.Inputs.Changes, metadata.Symbols, request.Preparation) ??
            (analyzed.Undecided is [var undecided, ..] ? $"{undecided} has code only a full compile decides" : null)) is { } obstacle)
        {
            return CutoffFinding<EditedMethodFacts>.Blocked(obstacle);
        }
        if (!_flowCalls.Pair(analyzed, request.Inputs.Previous.Contributions, request.Preparation)
            .Holds(out var flowCalls, out var unpaired))
        {
            return CutoffFinding<EditedMethodFacts>.Blocked(unpaired);
        }
        return _byRefEffects.Read(written, program, metadata,
            ReplaceableMethodClassifierFactory.Create(request.Preparation.OptimizationSettings.PatchableAssemblies)).Holds(out var effects, out var changed)
            ? new EditedMethodFacts(analyzed, flowCalls, effects)
            : CutoffFinding<EditedMethodFacts>.Blocked(changed);
    }
}
