// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// A type that the program has takes no place. That there are objects of it is known before the types an edit adds are placed: one may
/// be an interface that these objects convert to.
/// </summary>
internal sealed class MadeTypePlacer(IAppendedTypePlacer types, IFirstMadeTypeReader made, IEnumerable<IAddedTypeObstacleFinder> obstacles, IMadeTypeJoiner joiner) : IAppendedTypePlacer
{
    private readonly IAppendedTypePlacer _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IFirstMadeTypeReader _made = made ?? throw new ArgumentNullException(nameof(made));
    private readonly IAddedTypeObstacleFinder[] _obstacles = [.. obstacles ?? throw new ArgumentNullException(nameof(obstacles))];
    private readonly IMadeTypeJoiner _joiner = joiner ?? throw new ArgumentNullException(nameof(joiner));

    public CutoffFinding<KeptCompilation> Place(EarlyCutoffRequest request, KeptCompilation kept, WrittenMethods written, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(metadata);
        // Only a hot-reload build's program takes them.
        if (kept.Facts.PatchLedger is not { } ledger) return _types.Place(request, kept, written, metadata);
        var made = _made.Read(written.Analyzed.Methods, kept.Plans, request, metadata);
        if (made.IsEmpty) return _types.Place(request, kept, written, metadata);
        if (made.SelectMany(type => _obstacles.Select(finder => finder.Find(type, kept, request, metadata))).FirstOrDefault(static found => found is not null) is { } obstacle)
        {
            return CutoffFinding<KeptCompilation>.Blocked(obstacle);
        }
        var plans = _joiner.Join(kept.Plans, made);
        return _types.Place(request, kept with
        {
            Plans = plans,
            Units = new(kept.Units.Loaded, new(() => kept.Units.Answers.With(plans.Layouts))),
            Facts = kept.Facts with { PatchLedger = ledger with { MadeTypes = [.. ledger.MadeTypes, .. made.Select(static type => new MadeType(type))] } },
        }, written, metadata);
    }
}
