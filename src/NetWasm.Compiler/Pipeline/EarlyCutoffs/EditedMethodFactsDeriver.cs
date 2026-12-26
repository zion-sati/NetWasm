// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedMethodFactsDeriver(
    IContributionObstacleFinder contributions,
    IFoldedReadObstacleFinder foldedReads,
    IEvaluatedMethodObstacleFinder evaluations,
    IEditedFlowCallPairer flowCalls,
    IEditedByRefEffectsReader byRefEffects) : IEditedMethodFactsDeriver
{
    private readonly IContributionObstacleFinder _contributions = contributions ?? throw new ArgumentNullException(nameof(contributions));
    private readonly IFoldedReadObstacleFinder _foldedReads = foldedReads ?? throw new ArgumentNullException(nameof(foldedReads));
    private readonly IEvaluatedMethodObstacleFinder _evaluations = evaluations ?? throw new ArgumentNullException(nameof(evaluations));
    private readonly IEditedFlowCallPairer _flowCalls = flowCalls ?? throw new ArgumentNullException(nameof(flowCalls));
    private readonly IEditedByRefEffectsReader _byRefEffects = byRefEffects ?? throw new ArgumentNullException(nameof(byRefEffects));

    public CutoffFinding<EditedMethodFacts> Derive(EarlyCutoffRequest request, UnitProgramFacts program, WrittenMethods written,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(written);
        var analyzed = written.Analyzed;
        if ((_contributions.Find(written, program, request.Inputs, metadata) ?? _foldedReads.Find(analyzed, program.FieldWrites, metadata) ??
            _evaluations.Find(analyzed, program.EvaluatedMethods) ??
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
