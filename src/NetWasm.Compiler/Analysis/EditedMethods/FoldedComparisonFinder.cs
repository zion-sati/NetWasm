// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis.EditedMethods;

// The program can't make the Type object of a type that it folded a comparison with, and no edit that would is served
// (FoldedTypeObstacleFinder). A comparison with any other type stays, which is right whether or not the program can make it.
internal sealed class FoldedComparisonFinder(IReadOnlySet<InputFingerprint> items, IProgramItemHasher hasher) : IFoldedComparisonFinder
{
    private readonly IReadOnlySet<InputFingerprint> _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public ImmutableArray<TypeSwitchGroup> Find(ReachableMethodAnalysis method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var groups = method.TypeSwitchGroups;
        var folded = ImmutableArray.CreateBuilder<TypeSwitchGroup>();
        var gone = new bool[groups.Length];
        for (var group = 0; group < groups.Length; group++)
        {
            var parent = groups[group].Parent;
            gone[group] = parent >= 0 && gone[parent];
            if (gone[group] || !_items.Contains(_hasher.Hash(ProgramItemKinds.FoldedTypes, groups[group].Type.CanonicalName))) continue;
            gone[group] = true;
            folded.Add(groups[group]);
        }

        return folded.ToImmutable();
    }
}
