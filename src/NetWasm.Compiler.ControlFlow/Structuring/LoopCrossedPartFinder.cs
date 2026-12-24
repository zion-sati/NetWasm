// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// A loop's exits need not meet: one may throw, as a foreach over a list does when the list has changed. The loop then
// ends at one of them and is laid out with the others' code inside it, up to the end of the protected block. A
// protected block divided into parts at its nested groups' tries ends that code at the next try: the exit's step into
// the try fell back into the loop. Such a block is laid out as one range. A leave steps out of a nested group
// through the group's continuations, so it needs no such range.
internal sealed class LoopCrossedPartFinder : ILoopCrossedPartFinder
{
    public IReadOnlySet<ExceptionGroupSource> Find(
        ControlFlowStructuringState state,
        IReadOnlyList<NestedFlowGroup> groups)
    {
        var graph = state.Graph;
        var found = new HashSet<ExceptionGroupSource>();
        var parents = groups
            .SelectMany(group => group.ProtectedChildren.Select(child => (child.TryOffset, group.Source)))
            .ToLookup(entry => entry.TryOffset, entry => entry.Source);
        foreach (var loop in state.LoopsByHeader.Values)
        {
            var laidOut = loop.Component;
            foreach (var block in laidOut.Where(block => !loop.CoreComponent.Contains(block)))
            {
                foreach (var parent in parents[graph.GetBlock(block).StartOffset])
                {
                    if (graph.Predecessors[block].Any(predecessor => laidOut.Contains(predecessor) && Steps(predecessor, parent)))
                    {
                        found.Add(parent);
                    }
                }
            }
        }
        return found;

        bool Steps(int block, ExceptionGroupSource parent)
        {
            var from = graph.GetBlock(block);
            return from.StartOffset >= parent.TryOffset && from.StartOffset < parent.TryEnd &&
                from.Terminator.Operation != CilOperation.Leave;
        }
    }
}
