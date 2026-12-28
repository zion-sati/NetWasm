// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Follows the local from each store of the object to where it is cleared. Any instruction of a block may throw, and each block
// followed held the object at some time, so its handlers may start with it. A leave runs the finally blocks on its way, and a
// catch with a filter starts after the filter, for which the graph has no edge.
internal sealed class MadeWhileHeldDecider : IMadeWhileHeldDecider
{
    public bool IsMadeWhileHeld(ControlFlowGraph graph, NullOrObjectLocal local)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(local);
        var instructions = graph.MethodBody.Instructions;
        var places = new Places(instructions[local.Made].Offset, [.. local.ObjectStores.Select(store => instructions[store].Offset)],
            [.. local.NullStores.Select(store => instructions[store].Offset)]);
        var filtered = graph.MethodBody.ExceptionRegions.Where(static region => region.FilterOffset is not null)
            .SelectMany(region => graph.Blocks
                .Where(block => region.FilterOffset <= block.StartOffset && block.StartOffset < region.HandlerOffset)
                .Select(block => (Filter: block.Index, Handler: graph.GetBlockAtOffset(region.HandlerOffset).Index)))
            .ToLookup(static pair => pair.Filter, static pair => pair.Handler);
        var pending = new Queue<(BasicBlock Block, bool Held)>(graph.Blocks
            .Where(block => block.Instructions.Any(instruction => places.Stored.Contains(instruction.Offset))).Select(static block => (block, false)));
        var reached = new HashSet<int>();
        while (pending.TryDequeue(out var next))
        {
            var (made, held) = Follow(next.Block, places, next.Held);
            if (made) return true;
            var block = next.Block.Index;
            IEnumerable<int> after = held ? [.. graph.Successors[block], .. graph.FinallySuccessors[block]] : [];
            foreach (var entered in after.Concat(graph.ExceptionalSuccessors[block]).Concat(filtered[block]).Where(reached.Add)) pending.Enqueue((graph.Blocks[entered], true));
        }
        return false;
    }

    // Whether the block makes the object while the local holds one, and whether the local holds one at its end.
    private static (bool Made, bool Held) Follow(BasicBlock block, Places places, bool held)
    {
        foreach (var instruction in block.Instructions)
        {
            if (held && instruction.Offset == places.Made) return (true, held);
            held = places.Stored.Contains(instruction.Offset) || held && !places.Cleared.Contains(instruction.Offset);
        }
        return (false, held);
    }

    // The offsets of the instructions that keep the new object in its own local, that store it in the followed one, and that
    // store null there.
    private sealed record Places(int Made, HashSet<int> Stored, HashSet<int> Cleared);
}
