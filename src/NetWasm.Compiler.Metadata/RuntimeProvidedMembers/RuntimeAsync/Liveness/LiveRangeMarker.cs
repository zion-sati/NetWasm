// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;

// Walks backward from a variable's reads to where it is written.
internal sealed class LiveRangeMarker : ILiveRangeMarker
{
    public void Mark(IReadOnlyList<IReadOnlyList<int>> predecessors, VariableTouches touches,
        IEnumerable<KeyValuePair<int, IReadOnlyList<int>>> reads, IReadOnlyDictionary<int, HashSet<int>> liveAfter)
    {
        ArgumentNullException.ThrowIfNull(predecessors);
        ArgumentNullException.ThrowIfNull(touches);
        ArgumentNullException.ThrowIfNull(reads);
        ArgumentNullException.ThrowIfNull(liveAfter);
        // Stamps mark, per variable, the positions found live-in and live-out without clearing between variables.
        var liveInStamp = new int[predecessors.Count];
        var liveOutStamp = new int[predecessors.Count];
        var pending = new Stack<int>();
        var stamp = 0;
        foreach (var (variable, starts) in reads)
        {
            stamp++;
            foreach (var position in starts)
            {
                liveInStamp[position] = stamp;
                pending.Push(position);
            }
            while (pending.TryPop(out var position))
            {
                foreach (var predecessor in predecessors[position])
                {
                    if (liveOutStamp[predecessor] == stamp) continue;
                    liveOutStamp[predecessor] = stamp;
                    if (liveAfter.TryGetValue(predecessor, out var live)) live.Add(variable);
                    if (liveInStamp[predecessor] == stamp || !touches.LiveBefore(predecessor, variable, liveAfter: true)) continue;
                    liveInStamp[predecessor] = stamp;
                    pending.Push(predecessor);
                }
            }
        }
    }
}
