// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

internal sealed class AggregateSsaValueNumberer : IAggregateSsaValueNumberer
{
    public AggregateSsaValues Number(
        AggregateSsaGraph graph,
        AggregateSsaInputs inputs,
        IReadOnlyDictionary<StructuredBlockId, ImmutableHashSet<ManagedAggregateSsaLane>> liveIn)
    {
        var nextValue = 0;
        var initialValues = inputs.Lanes.ToImmutableDictionary(
            lane => lane,
            _ => new ManagedAggregateSsaValue(nextValue++));
        var definitions = initialValues
            .Select(pair => new ManagedAggregateSsaDefinition(
                pair.Value,
                pair.Key,
                ManagedAggregateSsaDefinitionKind.Initial,
                graph.Entry,
                null))
            .ToList();
        var phiValues = ImmutableDictionary.CreateBuilder<
            (StructuredBlockId Block, ManagedAggregateSsaLane Lane),
            ManagedAggregateSsaValue>();
        foreach (var block in graph.Blocks.Keys.OrderBy(block => block.Value))
        {
            if (graph.Predecessors[block].Length < 2)
            {
                continue;
            }
            foreach (var lane in liveIn[block].OrderBy(AggregateSsaLanes.Order))
            {
                var value = new ManagedAggregateSsaValue(nextValue++);
                phiValues.Add((block, lane), value);
                definitions.Add(new(value, lane, ManagedAggregateSsaDefinitionKind.Phi, block, null));
            }
        }

        var storeValues = ImmutableDictionary.CreateBuilder<
            (int InstructionOffset, ManagedAggregateSsaLane Lane),
            ManagedAggregateSsaValue>();
        foreach (var access in inputs.Accesses.Values
                     .Where(access => access.Writes)
                     .OrderBy(access => access.InstructionOffset))
        {
            foreach (var lane in AggregateSsaLanes.Accessed(access))
            {
                var value = new ManagedAggregateSsaValue(nextValue++);
                storeValues.Add((access.InstructionOffset, lane), value);
                definitions.Add(new(
                    value,
                    lane,
                    ManagedAggregateSsaDefinitionKind.Store,
                    access.Block,
                    access.InstructionOffset));
            }
        }

        foreach (var (offset, reloaded) in inputs.ReloadLanes.OrderBy(pair => pair.Key))
        {
            foreach (var lane in reloaded)
            {
                var value = new ManagedAggregateSsaValue(nextValue++);
                storeValues.Add((offset, lane), value);
                definitions.Add(new(value, lane, ManagedAggregateSsaDefinitionKind.Reload,
                    graph.BlockByInstruction[offset], offset));
            }
        }
        return new(initialValues, phiValues.ToImmutable(), storeValues.ToImmutable(), [.. definitions]);
    }
}
