// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// Proves a read anticipated from its region's start up to it, counting the landings before it at once and going on
// from where the region's progress stopped, so a region with many reads is read once.
internal sealed class AnticipatedReadProver : IAnticipatedReadProver
{
    public bool Proves(MethodBranchLayout layout, RoslynLoop loop, int start, AnticipationProgress progress)
    {
        if (layout.Blocks[start] != layout.Blocks[loop.Jump]) return false;
        // The region's first instruction is a branch's target (the test's the entry jump's, the body's the backward
        // branch's), so a read before it, or after a later landing, has a landing between.
        if (layout.LandedBefore[start + 1] != layout.LandedBefore[progress.Start + 1]) return false;
        var instructions = layout.Instructions;
        var outside = layout.Blocks[loop.Jump] == (-1, -1);
        var index = progress.Reached;
        while (index < start)
        {
            if (progress.Moved.TryGetValue(index, out var end))
            {
                index = end + 1;
                continue;
            }
            var passes = instructions[index].Operation switch
            {
                CilOperation.Nop or CilOperation.LoadLocal or CilOperation.LoadArgument or CilOperation.LoadInt32 or
                    CilOperation.LoadInt64 or CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadNull or
                    CilOperation.Duplicate => true,
                CilOperation.StoreLocal or CilOperation.StoreArgument => outside,
                _ => false,
            };
            if (!passes) break;
            index++;
        }
        progress.Reached = index;
        return index >= start;
    }
}
