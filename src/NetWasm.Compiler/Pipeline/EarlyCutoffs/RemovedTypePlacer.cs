// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// An edit that takes types away or brings them back changes the type table too, and need not add a type.
internal sealed class RemovedTypePlacer(IAppendedTypePlacer appended, IAppendedTypeTableWriter tables, ITypeRegistrationPlanner registrations) : IAppendedTypePlacer
{
    private readonly IAppendedTypePlacer _appended = appended ?? throw new ArgumentNullException(nameof(appended));
    private readonly IAppendedTypeTableWriter _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly ITypeRegistrationPlanner _registrations = registrations ?? throw new ArgumentNullException(nameof(registrations));

    public CutoffFinding<KeptCompilation> Place(EarlyCutoffRequest request, KeptCompilation kept, WrittenMethods written, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        // The table is written once, with the added types.
        if (!_appended.Place(request, kept, written, metadata).Holds(out var placed, out var obstacle)) return CutoffFinding<KeptCompilation>.Blocked(obstacle);
        if (placed.AppendedTypes is not null || Gone(request.Inputs.Previous).SetEquals(Gone(request.Inputs.Current))) return placed;
        if (!_tables.Write(new([], ImmutableDictionary<int, ImmutableArray<int>>.Empty), placed, request).Holds(out var table, out var full)) return CutoffFinding<KeptCompilation>.Blocked(full);
        // The program may have had no use for any of them.
        if (table.Length == 0) return placed;
        return placed with
        {
            AppendedTypes = new([.. table],
                _registrations.Plan(placed.Plans.Numbers.StaticData[new(StaticDataKind.TypeTable, "")].Address, [], placed.Plans.Target.RuntimeImportSelection), []),
        };
    }

    private static HashSet<EntityKey> Gone(CompilationInputs inputs) =>
        [.. inputs.OlderImages.SelectMany(static image => image.Types.Select(type => new EntityKey(new(image.Assembly), type)))];
}
