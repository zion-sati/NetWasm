// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

// Up the zones from the target's innermost to the first that holds the offset too, so a transfer costs the zones it
// enters, not every zone around its target. Zones that overlap without nesting, and a target where no instruction
// starts, are answered by a scan of the regions.
internal sealed class EnteredZoneFinder : IEnteredZoneFinder
{
    public IReadOnlyList<ExceptionZone> Find(
        ImmutableArray<CilExceptionRegion> regions,
        ExceptionZoneNesting? nesting,
        int offset,
        int target)
    {
        if (nesting is null || !nesting.InnermostAt.TryGetValue(target, out var innermost))
        {
            return [.. regions.SelectMany(ExceptionZone.AllOf).Where(zone => zone.Holds(target) && !zone.Holds(offset)).Distinct()];
        }
        var entered = new List<ExceptionZone>();
        for (var range = innermost; range >= 0 && !nesting.Zones[range][0].Holds(offset); range = nesting.Parents[range])
        {
            entered.AddRange(nesting.Zones[range]);
        }
        return entered;
    }
}
