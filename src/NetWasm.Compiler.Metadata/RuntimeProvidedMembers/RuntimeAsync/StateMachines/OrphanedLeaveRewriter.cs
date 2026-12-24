// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

// One sweep, each region's bounds counted at their labels.
internal sealed class OrphanedLeaveRewriter : IOrphanedLeaveRewriter
{
    public void Rewrite(List<CilBodyElement> elements, ImmutableArray<CilBodyRegion> regions)
    {
        ArgumentNullException.ThrowIfNull(elements);
        var change = new Dictionary<CilBodyLabel, int>(ReferenceEqualityComparer.Instance);
        void Add(CilBodyLabel label, int delta) => change[label] = change.GetValueOrDefault(label) + delta;
        foreach (var region in regions)
        {
            Add(region.TryStart, 1);
            Add(region.TryEnd, -1);
            Add(region.FilterStart ?? region.HandlerStart, 1);
            Add(region.HandlerEnd, -1);
        }
        var depth = 0;
        for (var index = 0; index < elements.Count; index++)
        {
            if (elements[index] is CilBodyElement.Mark mark)
                depth += change.GetValueOrDefault(mark.Label);
            else if (depth == 0 && elements[index] is CilBodyElement.Branch { Operation: CilOperation.Leave } leave)
                elements[index] = leave with { Operation = CilOperation.Branch };
        }
    }
}
