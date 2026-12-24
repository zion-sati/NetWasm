// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// A node's memories flow forward to what reads it (a site's result, a variable's loads) until none gains any.
internal sealed class AddressMemoryFinder : IAddressMemoryFinder
{
    // The memories one site or variable may point into before it counts as pointing anywhere: the bound keeps
    // resolution linear in the body's size.
    internal const int MaximumMemories = 16;

    public AddressMemories Find(AddressUses uses)
    {
        ArgumentNullException.ThrowIfNull(uses);
        var count = uses.NodeCount;
        var memories = new HashSet<AddressMemory>[count];
        var unknown = new bool[count];
        var dependents = new List<int>[count];
        for (var node = 0; node < count; node++)
        {
            memories[node] = [];
            dependents[node] = [];
        }
        for (var node = 0; node < count; node++)
        {
            // A variable nothing is stored into is read where the body does not say what it holds.
            if (uses.Origins(node).Count == 0) unknown[node] = true;
            foreach (var origins in uses.Origins(node))
            {
                // A store of an address the body does not name (a pointer loaded from memory, a number).
                if (origins.IsDefaultOrEmpty) unknown[node] = true;
                foreach (var origin in origins)
                {
                    if (origin is AddressOrigin.Memory { Value: var memory }) Add(node, memory);
                    else if (uses.Node(origin) is { } from) dependents[from].Add(node);
                }
            }
        }
        var queue = new Queue<int>(Enumerable.Range(0, count));
        var queued = Enumerable.Repeat(true, count).ToArray();
        while (queue.TryDequeue(out var node))
        {
            queued[node] = false;
            foreach (var dependent in dependents[node])
            {
                if (Merge(dependent, node) && !queued[dependent])
                {
                    queued[dependent] = true;
                    queue.Enqueue(dependent);
                }
            }
        }
        return new(uses, memories, unknown);

        bool Merge(int node, int from)
        {
            var changed = !unknown[node] && unknown[from];
            unknown[node] |= unknown[from];
            foreach (var memory in memories[from]) changed |= Add(node, memory);
            return changed;
        }

        bool Add(int node, AddressMemory memory)
        {
            if (node < uses.Sites.Count && uses.Sites[node] is { Shifts: true } site && !memory.Type.Equals(site.Step))
                memory = memory with { Misaligned = true };
            if (memories[node].Count < MaximumMemories) return memories[node].Add(memory);
            if (memories[node].Contains(memory) || unknown[node]) return false;
            unknown[node] = true;
            return true;
        }
    }
}
