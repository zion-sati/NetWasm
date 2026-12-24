// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

internal sealed class AggregateSsaStateSolver : IAggregateSsaStateSolver
{
    public AggregateSsaStates Solve(AggregateSsaGraph graph, AggregateSsaInputs inputs, AggregateSsaValues values)
    {
        var entryStates = new Dictionary<StructuredBlockId, ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue>>();
        var exitStates = new Dictionary<StructuredBlockId, ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue>>();
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var block in graph.Blocks.Keys.OrderBy(block => block.Value))
            {
                var entry = EntryState(block, graph, inputs, values, exitStates);
                var exit = ApplyDefinitions(entry, graph.Blocks[block], inputs, values);
                if (!entryStates.TryGetValue(block, out var priorEntry) ||
                    !StateEquals(priorEntry, entry) ||
                    !exitStates.TryGetValue(block, out var priorExit) ||
                    !StateEquals(priorExit, exit))
                {
                    entryStates[block] = entry;
                    exitStates[block] = exit;
                    changed = true;
                }
            }
        }
        return new(entryStates.ToImmutableDictionary(), exitStates.ToImmutableDictionary());
    }

    private static ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue> EntryState(
        StructuredBlockId block,
        AggregateSsaGraph graph,
        AggregateSsaInputs inputs,
        AggregateSsaValues values,
        Dictionary<StructuredBlockId, ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue>> exitStates)
    {
        var state = ImmutableDictionary.CreateBuilder<ManagedAggregateSsaLane, ManagedAggregateSsaValue>();
        foreach (var lane in inputs.Lanes)
        {
            if (values.PhiValues.TryGetValue((block, lane), out var phi))
            {
                state.Add(lane, phi);
                continue;
            }
            if (block == graph.Entry || graph.Predecessors[block].Length == 0)
            {
                state.Add(lane, values.InitialValues[lane]);
                continue;
            }
            var predecessor = graph.Predecessors[block][0];
            state.Add(lane, exitStates.TryGetValue(predecessor, out var exit) ? exit[lane] : values.InitialValues[lane]);
        }
        return state.ToImmutable();
    }

    private static ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue> ApplyDefinitions(
        ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue> entry,
        StructuredBlockDefinition block,
        AggregateSsaInputs inputs,
        AggregateSsaValues values)
    {
        var state = entry.ToBuilder();
        foreach (var instruction in block.Instructions)
        {
            if (inputs.ReloadLanes.TryGetValue(instruction.Offset, out var reloaded))
            {
                foreach (var lane in reloaded)
                {
                    state[lane] = values.StoreValues[(instruction.Offset, lane)];
                }
            }
            if (!inputs.Accesses.TryGetValue(instruction.Offset, out var access) || !access.Writes)
            {
                continue;
            }
            foreach (var lane in AggregateSsaLanes.Accessed(access))
            {
                state[lane] = values.StoreValues[(instruction.Offset, lane)];
            }
        }
        return state.ToImmutable();
    }

    // Every state contains the same selected lanes; definitions only replace values.
    private static bool StateEquals(
        ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue> left,
        ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue> right) =>
        left.All(pair => right[pair.Key] == pair.Value);
}
