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
    IEditedStaticDataPlanner data,
    IEditedAnswerPlanner answers,
    IEditedMethodStructurer structurer,
    IEditedFilterPlacer filters,
    IEditedExceptionGroupPlanner exceptionGroups,
    IFunctionIndexResolverFactory functionIndexResolvers,
    IEditedRootMapPlanner rootMaps,
    IEditedDelegateTargetReader delegateTargets,
    IEditedCodeReadLedger codeReads,
    IEditedFunctionEmitter functions) : IEditedMethodPatcher
{
    private readonly IEditedMethodFactsDeriver _facts = facts ?? throw new ArgumentNullException(nameof(facts));
    private readonly IEditedStaticDataPlanner _data = data ?? throw new ArgumentNullException(nameof(data));
    private readonly IEditedAnswerPlanner _answers = answers ?? throw new ArgumentNullException(nameof(answers));
    private readonly IEditedMethodStructurer _structurer = structurer ?? throw new ArgumentNullException(nameof(structurer));
    private readonly IEditedFilterPlacer _filters = filters ?? throw new ArgumentNullException(nameof(filters));
    private readonly IEditedExceptionGroupPlanner _exceptionGroups = exceptionGroups ?? throw new ArgumentNullException(nameof(exceptionGroups));
    private readonly IFunctionIndexResolverFactory _functionIndexResolvers = functionIndexResolvers ?? throw new ArgumentNullException(nameof(functionIndexResolvers));
    private readonly IEditedRootMapPlanner _rootMaps = rootMaps ?? throw new ArgumentNullException(nameof(rootMaps));
    private readonly IEditedDelegateTargetReader _delegateTargets = delegateTargets ?? throw new ArgumentNullException(nameof(delegateTargets));
    private readonly IEditedCodeReadLedger _codeReads = codeReads ?? throw new ArgumentNullException(nameof(codeReads));
    private readonly IEditedFunctionEmitter _functions = functions ?? throw new ArgumentNullException(nameof(functions));

    public CutoffFinding<EditedMethodPatch> Patch(EarlyCutoffRequest request, KeptCompilation kept, EarlyCutoffStackTraces? stackTraces,
        WrittenMethods written, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(metadata);
        var plans = kept.Plans;
        if (!_facts.Derive(request, kept, written, metadata).Holds(out var facts, out var differs))
            return Blocked(differs);
        var analyzed = facts.Analyzed;

        var last = kept.Units.Answers;
        if (!_data.Plan(analyzed, kept.Facts.PatchLedger, plans, last, metadata, request.Options.Target).Holds(out var data, out var full)) return Blocked(full);
        if (!_answers.Plan(facts, plans.Program, metadata, stackTraces, data, last).Holds(out var own, out var unanswered)) return Blocked(unanswered);
        var answers = last.Overlaid(own.ByQuery,
            analyzed.Methods.Select(method => method.Method.CanonicalName).ToHashSet(StringComparer.Ordinal));

        var lowering = _structurer.Structure(analyzed, request.Preparation, metadata.Symbols);
        var replay = new UnitReplay(answers, plans,
            _functionIndexResolvers.Create(metadata.Methods, metadata.Symbols, plans.Target.FunctionIndices));
        if (!_filters.Place(written, lowering, plans.Numbers, data.Ledger).Holds(out var filters, out var unplaced)) return Blocked(unplaced);
        if (filters.Added is { } added) kept = kept with { AddedFilters = added, AppendedFrom = Math.Min(kept.AppendedFrom, added.FirstFunction) };
        if (!_exceptionGroups.Plan(written, lowering, kept.Units.Store, replay.Types, filters.Numbers, filters.Ledger).Holds(out var groups, out var regrouped))
            return Blocked(regrouped);
        foreach (var (group, clauses) in groups.Groups)
            own.ByQuery[(UnitQueryKind.ExceptionMetadata, UnitTargetKeys.ExceptionGroup(group))] = new UnitLookup<ExceptionGroupMetadata>(true, clauses);
        var rootMaps = _rootMaps.Plan(analyzed, lowering, replay.Values, answers, own, metadata);
        return _functions.Emit(written, lowering, rootMaps, replay, kept, metadata, request.Options.Target)
            .Holds(out var patch, out var unemitted)
            ? patch with
            {
                Content = patch.Content with
                {
                    Data = [.. kept.AppendedTypes?.Data ?? [], .. data.Added, .. groups.Added],
                    Registrations = kept.AppendedTypes?.Registrations ?? [],
                },
                Ledger = groups.Ledger is { } ledger
                    ? _codeReads.Extend(ledger with { DelegateTargets = _delegateTargets.Read(analyzed, ledger, plans.Program) }, request, analyzed)
                    : null,
            }
            : Blocked(unemitted);
    }

    private static CutoffFinding<EditedMethodPatch> Blocked(string obstacle) => CutoffFinding<EditedMethodPatch>.Blocked(obstacle);
}
