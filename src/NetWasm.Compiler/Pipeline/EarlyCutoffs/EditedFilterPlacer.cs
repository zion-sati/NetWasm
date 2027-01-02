// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// A filter reads its method's frame, so a method written again has filters of its own (FilterNamer), and those of the code before stay for
/// the calls that are still running. The runtime calls all of them through one function. An edit with new filters writes that function again: it
/// answers for the new ones, and asks the function it was before, which the edit adds as another, for the rest. A method that is again what it
/// was finds its old filters by their names and adds nothing, unless a full compile did without them.
/// </summary>
internal sealed class EditedFilterPlacer(IFilterFuncletPlanner filters) : IEditedFilterPlacer
{
    private readonly IFilterFuncletPlanner _filters = filters ?? throw new ArgumentNullException(nameof(filters));

    public CutoffFinding<EditedFilters> Place(WrittenMethods written, WasmMethodLoweringResult lowering, ProgramNumbers numbers, PatchLedger? ledger)
    {
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(lowering);
        ArgumentNullException.ThrowIfNull(numbers);
        // A number is never another filter's, also when the last full compile did without its filter.
        var running = numbers.Filters;
        if (ledger is not null) running = running.SetItems(ledger.Filters.Select(static filter => KeyValuePair.Create(filter.Name, filter.Number)));
        var planned = _filters.Plan(written.Analyzed.Methods.Select(method => new StructuredMethodEmission(new(method.Method.CanonicalName), lowering.Of(method.Method))), running);
        if (planned.Funclets.IsEmpty) return new EditedFilters(planned.Ids, Added: null, ledger);
        if (ledger is null) return CutoffFinding<EditedFilters>.Blocked($"{planned.Funclets[0].CallerIdentity.CanonicalName} has an exception filter");
        var answered = ledger.Filters.Select(static filter => filter.Number).ToHashSet();
        ImmutableArray<AppendedFilter> added = [.. planned.Numbers.Where(filter => !answered.Contains(filter.Value) && !numbers.Functions.ContainsKey(AddedFilterFunctionEmitter.FilterSymbol(filter.Value))).OrderBy(static filter => filter.Value)
            .Select(static filter => new AppendedFilter(filter.Key, filter.Value))];
        if (added.IsEmpty) return new EditedFilters(planned.Ids, Added: null, ledger);
        var given = added.Select(static filter => filter.Number).ToHashSet();
        var earlier = ledger.NextFunction + added.Length;
        return earlier >= ledger.EndFunction
            ? CutoffFinding<EditedFilters>.Blocked("the room for the functions of edits is full")
            : new EditedFilters(planned.Ids, new AddedFilters([.. planned.Funclets.Where(filter => given.Contains(filter.Id))], ledger.NextFunction, earlier),
                ledger with { NextFunction = earlier + 1, Filters = [.. ledger.Filters, .. added] });
    }
}
