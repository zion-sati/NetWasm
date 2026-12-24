// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal sealed class TryEntryPlanner : ITryEntryPlanner
{
    public TryEntryPlan Plan(IReadOnlySet<ExceptionZone> entered, IReadOnlyDictionary<int, TryReentry> reentries, int localCount)
    {
        var tries = entered.OrderBy(zone => zone.Start).ThenByDescending(zone => zone.End).ToArray();
        var targets = reentries.Values.GroupBy(reentry => reentry.Try)
            .ToDictionary(group => group.Key, group => group.Select(reentry => reentry.Target).Distinct().ToArray());
        return new(
            tries.GroupBy(zone => zone.Start).ToDictionary(group => group.Key, group => group.ToArray()),
            tries.Where(targets.ContainsKey).Select((zone, index) => (zone, Local: localCount + index))
                .ToDictionary(item => item.zone, item => item.Local),
            targets);
    }
}
