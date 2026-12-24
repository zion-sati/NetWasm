// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;

internal sealed class ExposedReadFinder : IExposedReadFinder
{
    public IReadOnlyDictionary<int, IReadOnlyList<int>> Find(VariableTouches touches)
    {
        ArgumentNullException.ThrowIfNull(touches);
        var reads = new Dictionary<int, IReadOnlyList<int>>();
        for (var position = 0; position < touches.ByPosition.Count; position++)
        {
            foreach (var variable in (touches.ByPosition[position] ?? []).Select(touch => touch.Variable).Distinct())
            {
                if (!touches.LiveBefore(position, variable, liveAfter: false)) continue;
                if (reads.TryGetValue(variable, out var at)) ((List<int>)at).Add(position);
                else reads[variable] = new List<int> { position };
            }
        }
        return reads;
    }
}
