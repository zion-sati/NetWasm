// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

internal sealed class AggregateSsaUsePlanner : IAggregateSsaUsePlanner
{
    public AggregateSsaUses Plan(
        AggregateSsaGraph graph,
        AggregateSsaInputs inputs,
        AggregateSsaValues values,
        ImmutableDictionary<StructuredBlockId, ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue>> entryStates)
    {
        var accessPlans = ImmutableDictionary.CreateBuilder<int, ManagedAggregateSsaAccess>();
        var materializationPlans = ImmutableArray.CreateBuilder<ManagedAggregateSsaMaterialization>();
        var materializationBlocks = new List<StructuredBlockId>();
        foreach (var block in graph.Blocks.Values.OrderBy(block => block.Id.Value))
        {
            var state = entryStates[block.Id].ToBuilder();
            foreach (var instruction in block.Instructions)
            {
                if (inputs.Materializations.TryGetValue(instruction.Offset, out var atInstruction))
                {
                    foreach (var materialization in atInstruction)
                    {
                        var incoming = inputs.LanesByStorage[materialization.Storage]
                            .OrderBy(AggregateSsaLanes.Order)
                            .Select(lane => new ManagedAggregateSsaLaneValue(lane, state[lane]))
                            .ToImmutableArray();
                        var reloaded = materialization.ReloadAfter
                            ? incoming.Select(value => new ManagedAggregateSsaLaneValue(
                                    value.Lane, values.StoreValues[(instruction.Offset, value.Lane)]))
                                .ToImmutableArray()
                            : ImmutableArray<ManagedAggregateSsaLaneValue>.Empty;
                        materializationPlans.Add(new(materialization, incoming) { Reloads = reloaded });
                        materializationBlocks.Add(block.Id);
                        foreach (var value in reloaded)
                        {
                            state[value.Lane] = value.Value;
                        }
                    }
                }
                if (!inputs.Accesses.TryGetValue(instruction.Offset, out var access))
                {
                    continue;
                }
                var affected = AggregateSsaLanes.Accessed(access).OrderBy(AggregateSsaLanes.Order).ToImmutableArray();
                var reads = access.Writes
                    ? ImmutableArray<ManagedAggregateSsaLaneValue>.Empty
                    : [.. affected.Select(lane => new ManagedAggregateSsaLaneValue(lane, state[lane]))];
                var writes = access.Writes
                    ? [.. affected.Select(lane =>
                    {
                        var value = values.StoreValues[(access.InstructionOffset, lane)];
                        state[lane] = value;
                        return new ManagedAggregateSsaLaneValue(lane, value);
                    })]
                    : ImmutableArray<ManagedAggregateSsaLaneValue>.Empty;
                accessPlans.Add(instruction.Offset, new(access, reads, writes));
            }
        }
        return new(accessPlans.ToImmutable(), materializationPlans.ToImmutable(), [.. materializationBlocks]);
    }
}
