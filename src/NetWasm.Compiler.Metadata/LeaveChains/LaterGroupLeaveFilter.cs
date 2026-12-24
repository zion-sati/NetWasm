// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

// Each step is a binary search of the try starts after the exited group's last handler.
internal sealed class LaterGroupLeaveFilter : ILaterGroupLeaveFilter
{
    private readonly IGroupEndFinder _groupEnds;

    public LaterGroupLeaveFilter(IGroupEndFinder groupEnds)
    {
        _groupEnds = groupEnds ?? throw new ArgumentNullException(nameof(groupEnds));
    }

    public IReadOnlyDictionary<int, LeaveExit> Filter(
        IReadOnlyDictionary<int, LeaveExit> exits,
        ExceptionScopes scopes,
        ImmutableArray<CilExceptionRegion> regions)
    {
        var tryStarts = regions.Select(region => region.TryOffset).Distinct().Order().ToArray();
        var groupEnds = _groupEnds.Find(regions);
        return exits
            .Where(pair => !PassesLaterGroup(pair.Value.Scopes, scopes, tryStarts, groupEnds))
            .ToDictionary(pair => pair.Key, pair => pair.Value);
    }

    private static bool PassesLaterGroup(
        IReadOnlyList<int> exited,
        ExceptionScopes scopes,
        int[] tryStarts,
        IReadOnlyDictionary<ScopeRange, int> groupEnds)
    {
        for (var step = 1; step < exited.Count; step++)
        {
            var after = groupEnds[scopes.Ranges[exited[step - 1]]];
            var index = Array.BinarySearch(tryStarts, after);
            if (index < 0) index = ~index;
            if (index < tryStarts.Length && tryStarts[index] < scopes.Ranges[exited[step]].End) return true;
        }
        return false;
    }
}
