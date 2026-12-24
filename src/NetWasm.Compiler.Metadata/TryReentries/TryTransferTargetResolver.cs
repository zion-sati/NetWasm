// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal sealed class TryTransferTargetResolver : ITryTransferTargetResolver
{
    public int Resolve(TryEntryPlan plan, TryEntryPlacement placement, CodeRange source, int target)
    {
        foreach (var zone in plan.TriesAt.GetValueOrDefault(target, []))
        {
            if (!zone.Covers(source)) return placement.Entries[zone];
        }
        return placement.Starts[target];
    }
}
