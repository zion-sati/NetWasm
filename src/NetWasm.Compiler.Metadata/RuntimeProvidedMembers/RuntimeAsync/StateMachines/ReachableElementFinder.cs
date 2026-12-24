// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal sealed class ReachableElementFinder : IReachableElementFinder
{
    public ImmutableArray<CilBodyElement> Find(IReadOnlyList<CilBodyElement> elements, ImmutableArray<CilBodyRegion> regions)
    {
        ArgumentNullException.ThrowIfNull(elements);
        var at = new Dictionary<CilBodyLabel, int>(ReferenceEqualityComparer.Instance);
        for (var index = 0; index < elements.Count; index++)
        {
            if (elements[index] is CilBodyElement.Mark mark) at[mark.Label] = index;
        }
        var reached = new bool[elements.Count];
        var pending = new Stack<int>();
        pending.Push(0);
        foreach (var region in regions)
        {
            pending.Push(at[region.HandlerStart]);
            if (region.FilterStart is { } filter) pending.Push(at[filter]);
        }
        while (pending.TryPop(out var index))
        {
            if (index >= elements.Count || reached[index]) continue;
            reached[index] = true;
            switch (elements[index])
            {
                case CilBodyElement.Branch branch:
                    pending.Push(at[branch.Target]);
                    if (branch.Operation is CilOperation.Branch or CilOperation.Leave) continue;
                    break;
                case CilBodyElement.Instruction
                {
                    Operation: CilOperation.Return or CilOperation.Throw or CilOperation.Rethrow or CilOperation.EndFinally or
                    CilOperation.EndFilter,
                }:
                    continue;
            }
            pending.Push(index + 1);
        }
        return [.. elements.Where((element, index) => element is CilBodyElement.Mark || reached[index])];
    }
}
