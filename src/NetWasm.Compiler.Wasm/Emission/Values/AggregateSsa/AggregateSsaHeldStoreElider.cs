// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

// A materialization stores every lane before a call takes the storage's address, but where the
// frame already holds a lane's value (stored or reloaded there since, on every path, and not
// written in a lane since) the store is left out, so the frame holds what it held. A loop's phi
// is held where each incoming edge holds its input.
internal sealed class AggregateSsaHeldStoreElider : IAggregateSsaHeldStoreElider
{
    // Whether two exits hold the same value in every lane, so a block's facts stopped changing.
    internal static bool HoldsTheSame(
        ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue> prior,
        ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue> exit) =>
        prior.Count == exit.Count &&
        prior.All(pair => exit.TryGetValue(pair.Key, out var value) && value == pair.Value);

    public ImmutableArray<ManagedAggregateSsaMaterialization> Elide(
        AggregateSsaGraph graph,
        ImmutableArray<ManagedAggregateSsaMaterialization> materializations,
        ImmutableArray<StructuredBlockId> materializationBlocks,
        ImmutableArray<ManagedAggregateSsaPhi> phis)
    {
        var inBlock = materializationBlocks
            .Select((block, index) => (Block: block, Index: index))
            .ToLookup(pair => pair.Block, pair => pair.Index);
        var phiByLane = phis.ToDictionary(phi => (phi.Block, phi.Lane));
        // A block's exit is known once some path reaches it; the entry block starts with nothing held.
        var exits = new Dictionary<StructuredBlockId, ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue>>();
        var pending = new Queue<StructuredBlockId>([graph.Entry]);
        while (pending.TryDequeue(out var block))
        {
            var held = Held(block).ToBuilder();
            foreach (var index in inBlock[block]) Hold(held, materializations[index]);
            var exit = held.ToImmutable();
            if (exits.TryGetValue(block, out var prior) && HoldsTheSame(prior, exit))
            {
                continue;
            }
            exits[block] = exit;
            foreach (var successor in graph.Successors[block]) pending.Enqueue(successor);
        }

        var result = materializations.ToBuilder();
        foreach (var block in graph.Blocks.Keys.Where(exits.ContainsKey))
        {
            var held = Held(block).ToBuilder();
            foreach (var index in inBlock[block])
            {
                var materialization = materializations[index];
                result[index] = materialization with
                {
                    Values = [.. materialization.Values.Where(value =>
                        !(held.TryGetValue(value.Lane, out var memory) && memory == value.Value))],
                };
                Hold(held, materialization);
            }
        }
        return result.ToImmutable();

        ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue> Held(StructuredBlockId block)
        {
            // A block other than the entry is reached through a predecessor that was.
            if (block == graph.Entry) return [];
            var reached = graph.Predecessors[block].Where(exits.ContainsKey).ToArray();
            var held = ImmutableDictionary.CreateBuilder<ManagedAggregateSsaLane, ManagedAggregateSsaValue>();
            foreach (var (lane, value) in exits[reached[0]])
            {
                if (phiByLane.TryGetValue((block, lane), out var phi))
                {
                    if (reached.All(predecessor => exits[predecessor].TryGetValue(lane, out var memory) &&
                            memory == phi.Incoming[predecessor]))
                    {
                        held.Add(lane, phi.Result);
                    }
                }
                else if (reached.All(predecessor =>
                             exits[predecessor].TryGetValue(lane, out var memory) && memory == value))
                {
                    held.Add(lane, value);
                }
            }
            return held.ToImmutable();
        }

        static void Hold(
            ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue>.Builder held,
            ManagedAggregateSsaMaterialization materialization)
        {
            foreach (var value in materialization.Values) held[value.Lane] = value.Value;
            foreach (var value in materialization.Reloads) held[value.Lane] = value.Value;
        }
    }
}
