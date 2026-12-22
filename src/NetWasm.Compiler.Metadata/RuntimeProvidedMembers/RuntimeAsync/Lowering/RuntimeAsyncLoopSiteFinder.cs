// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncLoopSiteFinder : IRuntimeAsyncLoopSiteFinder
{
    // Between a branch back to an earlier instruction and its target. One sweep over the awaits, in offset order, and the
    // loops by start, with the furthest end of those begun.
    public IReadOnlySet<int> Find(CilMethodBody body, ImmutableArray<RuntimeAsyncSite> sites)
    {
        var loops = body.Instructions
            .Where(instruction => instruction.Operand is CilOperand.BranchTarget { Offset: var target } &&
                target <= instruction.Offset)
            .Select(instruction => (Start: ((CilOperand.BranchTarget)instruction.Operand).Offset, End: instruction.Offset))
            .OrderBy(loop => loop.Start)
            .ToArray();
        var inside = new HashSet<int>();
        var next = 0;
        var furthest = -1;
        for (var site = 0; site < sites.Length; site++)
        {
            var offset = sites[site].Offset;
            while (next < loops.Length && loops[next].Start <= offset) furthest = Math.Max(furthest, loops[next++].End);
            if (furthest >= offset) inside.Add(offset);
        }
        return inside;
    }
}
