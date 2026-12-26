// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// Each allocation is passed on from the starts it reaches to those that ask about them, once for each start. A start
// nothing reaches has none, and agrees with any.
internal sealed class OriginAgreementVerifier : IOriginAgreementVerifier
{
    public bool Verify(IReadOnlyDictionary<BlockLocal, ImmutableArray<LocalOrigin>> origins)
    {
        ArgumentNullException.ThrowIfNull(origins);
        var asking = origins
            .SelectMany(static start => start.Value.Where(static origin => origin.Allocation is null).Select(origin => (origin.Start, By: start.Key)))
            .ToLookup(static pair => pair.Start, static pair => pair.By);
        var pending = new Queue<(BlockLocal Start, int Allocation)>(origins.SelectMany(static start =>
            start.Value.Where(static origin => origin.Allocation is not null).Select(origin => (start.Key, origin.Allocation!.Value))));
        var known = new Dictionary<BlockLocal, int>();
        while (pending.TryDequeue(out var next))
        {
            if (known.TryGetValue(next.Start, out var allocation))
            {
                if (allocation != next.Allocation) return false;
                continue;
            }

            known.Add(next.Start, next.Allocation);
            foreach (var by in asking[next.Start]) pending.Enqueue((by, next.Allocation));
        }

        return true;
    }
}
