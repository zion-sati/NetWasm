// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.LoopInvariantFields;

// A local is stable when its one store is outside the loop and always runs before the preheader's jump.
internal sealed class LoopStableLocalDecider : ILoopStableLocalDecider
{
    public bool IsStable(int local, LocalStoreSites sites, ImmutableHashSet<int> loop, BasicBlock preheader)
    {
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(loop);
        ArgumentNullException.ThrowIfNull(preheader);
        if (!sites.Stores.TryGetValue(local, out var stores) || stores is not [var store])
        {
            return false;
        }

        // The preheader's last instruction is its jump, so a store in that block is before it.
        var block = sites.Blocks[store.Offset];
        return !loop.Contains(block) && sites.Dominators.Dominates(block, preheader.Index);
    }
}
