// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class AppendedTypePlacer(
    IAddedTypeReader types,
    IEnumerable<IAddedTypeObstacleFinder> obstacles,
    IAddedTypeLayouter layouter,
    IAddedTypeRelationReader relations,
    IAppendedTypeEncoder encoder,
    IAppendedTypeObjectPlacer objects,
    IAppendedTypeJoiner joiner,
    IAppendedTypeTableWriter tables,
    IAppendedTypeNamer namer,
    ITypeSymbolSidecarExtender sidecars,
    ITypeRegistrationPlanner registrations) : IAppendedTypePlacer
{
    private readonly IAddedTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IAddedTypeObstacleFinder[] _obstacles = [.. obstacles ?? throw new ArgumentNullException(nameof(obstacles))];
    private readonly IAddedTypeLayouter _layouter = layouter ?? throw new ArgumentNullException(nameof(layouter));
    private readonly IAddedTypeRelationReader _relations = relations ?? throw new ArgumentNullException(nameof(relations));
    private readonly IAppendedTypeEncoder _encoder = encoder ?? throw new ArgumentNullException(nameof(encoder));
    private readonly IAppendedTypeObjectPlacer _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly IAppendedTypeJoiner _joiner = joiner ?? throw new ArgumentNullException(nameof(joiner));
    private readonly IAppendedTypeTableWriter _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly IAppendedTypeNamer _namer = namer ?? throw new ArgumentNullException(nameof(namer));
    private readonly ITypeSymbolSidecarExtender _sidecars = sidecars ?? throw new ArgumentNullException(nameof(sidecars));
    private readonly ITypeRegistrationPlanner _registrations = registrations ?? throw new ArgumentNullException(nameof(registrations));

    public CutoffFinding<KeptCompilation> Place(EarlyCutoffRequest request, KeptCompilation kept, WrittenMethods written, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(metadata);
        // Only an edit of a hot-reload build may add a type.
        if (kept.Facts.PatchLedger is not { } ledger) return kept;
        var numbers = kept.Plans.Numbers;
        var missing = _types.Read(written.Analyzed.Methods, numbers, request.Metadata, metadata);
        if (missing.IsEmpty) return kept;
        var definitions = missing.Select(metadata.Types.GetTypeDefinition).ToArray();
        var last = kept.Units.Answers;
        if (definitions.SelectMany(type => _obstacles.Select(finder => finder.Find(type, kept, request, metadata))).FirstOrDefault(static found => found is not null) is { } obstacle)
        {
            return Blocked(obstacle);
        }
        var next = numbers.Types.Values.Max(static number => number.TypeId) + 1;
        if (!_layouter.Layout(missing, next, request.Options.Target, last, request.Metadata, metadata).Holds(out var layouts, out var unplaced)) return Blocked(unplaced);
        if (!_relations.Read(layouts.Types, kept, request, metadata).Holds(out var related, out var unrelated)) return Blocked(unrelated);
        if (!_objects.Place(_encoder.Encode(layouts), ledger, last, request.Metadata, request.Options.Target).Holds(out var objects, out var crowded)) return Blocked(crowded);
        var plans = _joiner.Join(kept.Plans, objects.Added);
        var joined = kept with
        {
            Plans = plans,
            Units = new(kept.Units.Loaded, new(() => last.With(plans.Layouts))),
            Facts = kept.Facts with { PatchLedger = objects.Ledger },
        };
        if (!_tables.Write([.. related], joined, request.Inputs.Previous.Items, request.Options.Target).Holds(out var table, out var full)) return Blocked(full);
        var names = _namer.Name(layouts.Types, metadata);
        return joined with
        {
            Facts = joined.Facts with
            {
                TypeSymbols = joined.Facts.TypeSymbols is { Length: >= SymbolSidecarWriter.HeaderSize } sidecar ? _sidecars.Extend(sidecar, names) : joined.Facts.TypeSymbols,
            },
            AppendedTypes = new([.. table, .. objects.Data],
                _registrations.Plan(numbers.StaticData[new(StaticDataKind.TypeTable, "")].Address, objects.Runs, plans.Target.RuntimeImportSelection), names)
            {
                Objects = objects.Runs,
                NameReceiver = request.Preparation.TypeNameReceiver is { } receiver && plans.Target.FunctionIndices.DirectMethods.TryGetValue(receiver, out var index)
                    ? index.Value
                    : null,
            },
        };
    }

    private static CutoffFinding<KeptCompilation> Blocked(string obstacle) => CutoffFinding<KeptCompilation>.Blocked(obstacle);
}
