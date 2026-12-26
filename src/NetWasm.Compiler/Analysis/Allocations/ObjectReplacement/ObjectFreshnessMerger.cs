// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal sealed class ObjectFreshnessMerger : IObjectFreshnessMerger
{
    public bool Merge(Dictionary<int, int[]> states, int index, int[] state)
    {
        ArgumentNullException.ThrowIfNull(states);
        ArgumentNullException.ThrowIfNull(state);
        if (!states.TryGetValue(index, out var kept))
        {
            states.Add(index, [.. state]);
            return true;
        }
        var changed = false;
        for (var slot = 0; slot < kept.Length; slot++)
        {
            if (kept[slot] == state[slot] || kept[slot] == ObjectFreshnessStates.Stale) continue;
            kept[slot] = ObjectFreshnessStates.Stale;
            changed = true;
        }
        return changed;
    }
}
