// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedMethodPatcher(
    IEditedMethodFactsDeriver facts,
    IUnitStoreLoader stores,
    IEditedStringPlanner strings,
    IEditedAnswerPlanner answers,
    IEditedMethodStructurer structurer,
    IExceptionGroupObstacleFinder exceptionGroups,
    IFunctionIndexResolverFactory functionIndexResolvers,
    IEditedRootMapPlanner rootMaps,
    IEditedFunctionEmitter functions) : IEditedMethodPatcher
{
    private readonly IEditedMethodFactsDeriver _facts = facts ?? throw new ArgumentNullException(nameof(facts));
    private readonly IUnitStoreLoader _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    private readonly IEditedStringPlanner _strings = strings ?? throw new ArgumentNullException(nameof(strings));
    private readonly IEditedAnswerPlanner _answers = answers ?? throw new ArgumentNullException(nameof(answers));
    private readonly IEditedMethodStructurer _structurer = structurer ?? throw new ArgumentNullException(nameof(structurer));
    private readonly IExceptionGroupObstacleFinder _exceptionGroups = exceptionGroups ?? throw new ArgumentNullException(nameof(exceptionGroups));
    private readonly IFunctionIndexResolverFactory _functionIndexResolvers = functionIndexResolvers ?? throw new ArgumentNullException(nameof(functionIndexResolvers));
    private readonly IEditedRootMapPlanner _rootMaps = rootMaps ?? throw new ArgumentNullException(nameof(rootMaps));
    private readonly IEditedFunctionEmitter _functions = functions ?? throw new ArgumentNullException(nameof(functions));

    public CutoffFinding<EditedMethodPatch> Patch(EarlyCutoffRequest request, KeptCompilation kept, EarlyCutoffStackTraces? stackTraces,
        IReadOnlyCollection<EntityKey> edited, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(metadata);
        var functions = UnitFunctionIndices.Read(kept.Compile.FunctionIndices);
        if (functions.Functions.Count == 0) return Blocked("the last compile kept no function indices");
        var plans = kept.Plans;
        if (!_facts.Derive(request, plans.Program, edited, metadata).Holds(out var facts, out var differs))
            return Blocked(differs);
        var analyzed = facts.Analyzed;

        using var store = _stores.Load(request.Inputs.Directory);
        var last = UnitAnswers.Over(store, metadata.Methods, metadata.Fields);
        if (!_strings.Plan(analyzed, kept.Facts.PatchLedger, last, request.Options.Target).Holds(out var literals, out var full)) return Blocked(full);
        if (!_answers.Plan(facts, stackTraces, literals, last).Holds(out var own, out var unanswered)) return Blocked(unanswered);
        var answers = last.Overlaid(own.ByQuery,
            analyzed.Methods.Select(method => method.Method.CanonicalName).ToHashSet(StringComparer.Ordinal));

        var lowering = _structurer.Structure(analyzed, request.Preparation, metadata.Symbols);
        if (_exceptionGroups.Find(analyzed, lowering, store) is { } regrouped) return Blocked(regrouped);

        var replay = new UnitReplay(answers, plans,
            _functionIndexResolvers.Create(metadata.Methods, metadata.Symbols, plans.Target.FunctionIndices));
        var rootMaps = _rootMaps.Plan(analyzed, lowering, replay.Values, answers, own, metadata);
        return _functions.Emit(analyzed, lowering, rootMaps, replay, functions, metadata, request.Options.Target)
            .Holds(out var patch, out var unemitted)
            ? patch with { Content = patch.Content with { Data = literals.Added }, Ledger = literals.Ledger }
            : Blocked(unemitted);
    }

    private static CutoffFinding<EditedMethodPatch> Blocked(string obstacle) => CutoffFinding<EditedMethodPatch>.Blocked(obstacle);
}
