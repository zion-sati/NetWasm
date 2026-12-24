// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

internal sealed class AggregateSsaLivenessFinder : IAggregateSsaLivenessFinder
{
    public IReadOnlyDictionary<StructuredBlockId, ImmutableHashSet<ManagedAggregateSsaLane>> Find(
        AggregateSsaGraph graph,
        AggregateSsaInputs inputs)
    {
        var blocks = graph.Blocks;
        var uses = blocks.Keys.ToDictionary(
            block => block,
            _ => ImmutableHashSet.CreateBuilder<ManagedAggregateSsaLane>());
        var definitions = blocks.Keys.ToDictionary(
            block => block,
            _ => ImmutableHashSet.CreateBuilder<ManagedAggregateSsaLane>());
        foreach (var block in blocks.Values)
        {
            foreach (var instruction in block.Instructions)
            {
                if (inputs.Materializations.TryGetValue(instruction.Offset, out var atInstruction))
                {
                    foreach (var materialization in atInstruction)
                    {
                        foreach (var lane in inputs.LanesByStorage[materialization.Storage])
                        {
                            if (!definitions[block.Id].Contains(lane))
                            {
                                uses[block.Id].Add(lane);
                            }
                            if (materialization.ReloadAfter)
                            {
                                definitions[block.Id].Add(lane);
                            }
                        }
                    }
                }
                if (!inputs.Accesses.TryGetValue(instruction.Offset, out var access))
                {
                    continue;
                }
                foreach (var lane in AggregateSsaLanes.Accessed(access))
                {
                    if (access.Writes)
                    {
                        definitions[block.Id].Add(lane);
                    }
                    else if (!definitions[block.Id].Contains(lane))
                    {
                        uses[block.Id].Add(lane);
                    }
                }
            }
        }

        var liveIn = blocks.Keys.ToDictionary(
            block => block,
            _ => ImmutableHashSet<ManagedAggregateSsaLane>.Empty);
        var liveOut = blocks.Keys.ToDictionary(
            block => block,
            _ => ImmutableHashSet<ManagedAggregateSsaLane>.Empty);
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var block in blocks.Keys.OrderByDescending(block => block.Value))
            {
                var outgoing = graph.Successors[block]
                    .SelectMany(successor => liveIn[successor])
                    .ToImmutableHashSet();
                var incoming = uses[block]
                    .Union(outgoing.Except(definitions[block]))
                    .ToImmutableHashSet();
                if (!outgoing.SetEquals(liveOut[block]) || !incoming.SetEquals(liveIn[block]))
                {
                    liveOut[block] = outgoing;
                    liveIn[block] = incoming;
                    changed = true;
                }
            }
        }
        return liveIn;
    }
}
