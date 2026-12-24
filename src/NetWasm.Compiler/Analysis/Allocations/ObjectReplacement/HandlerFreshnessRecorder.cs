// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// A point inside a protected region can transfer to its handler.
internal sealed class HandlerFreshnessRecorder(IObjectFreshnessMerger merger) : IHandlerFreshnessRecorder
{
    private readonly IObjectFreshnessMerger _merger = merger ?? throw new ArgumentNullException(nameof(merger));

    public bool Record(CilMethodBody body, ObjectFreshnessStates states, int offset, int[] state)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(states);
        var changed = false;
        for (var index = 0; index < body.ExceptionRegions.Length; index++)
        {
            var region = body.ExceptionRegions[index];
            if (offset >= region.TryOffset && offset < region.TryOffset + region.TryLength)
            {
                changed |= _merger.Merge(states.Handlers, index, state);
            }
        }
        return changed;
    }
}
