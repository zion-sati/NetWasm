// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

// A call needs a promoted local written back only when a lane may have been stored since the last call that had it:
// the written set flows along the blocks' edges to a fixed point.
internal sealed class AggregateSynchronizationPlanner : IAggregateSynchronizationPlanner
{
    public ImmutableDictionary<int, AddressTakenAggregateCallSynchronization> Plan(
        StructuredMethod method,
        ImmutableHashSet<int> promotedLocals,
        ImmutableDictionary<int, AddressTakenAggregateProjection> projections,
        IReadOnlyDictionary<int, PendingCallSynchronization> callEffects)
    {
        var relevantCalls = callEffects
            .Select(pair => new
            {
                pair.Key,
                Locals = pair.Value.Locals.Where(promotedLocals.Contains)
                    .ToImmutableHashSet(),
                Reloads = pair.Value.Reloads.Where(promotedLocals.Contains)
                    .ToImmutableHashSet(),
            })
            .Where(call => !call.Locals.IsEmpty)
            .ToDictionary(
                call => call.Key,
                call => (call.Locals, call.Reloads));
        if (relevantCalls.Count == 0)
        {
            return [];
        }

        var operations = method.Header.Instructions.ToDictionary(
            instruction => instruction.Offset,
            instruction => instruction.Operation);
        var stores = projections
            .Where(pair => operations[pair.Key] == CilOperation.StoreField)
            .ToDictionary(pair => pair.Key, pair => pair.Value.LocalIndex);
        var inputs = new Dictionary<StructuredBlockId, HashSet<int>>
        {
            [method.EntryBlock] = [],
        };
        var outputs = new Dictionary<StructuredBlockId, HashSet<int>>();
        var pending = new Queue<StructuredBlockId>();
        var queued = new HashSet<StructuredBlockId>();
        pending.Enqueue(method.EntryBlock);
        queued.Add(method.EntryBlock);
        var required = new Dictionary<int, PendingCallSynchronization>();
        while (pending.TryDequeue(out var blockId))
        {
            queued.Remove(blockId);
            var block = method.Blocks[blockId];
            var dirty = new HashSet<int>(inputs[blockId]);
            foreach (var instruction in block.Instructions)
            {
                if (stores.TryGetValue(instruction.Offset, out var storedLocal))
                {
                    dirty.Add(storedLocal);
                }
                if (!relevantCalls.TryGetValue(
                        instruction.Offset,
                        out var synchronization))
                {
                    continue;
                }

                var before = synchronization.Locals
                    .Where(dirty.Contains)
                    .ToArray();
                if (before.Length != 0 || synchronization.Reloads.Count != 0)
                {
                    if (!required.TryGetValue(
                            instruction.Offset,
                            out var selected))
                    {
                        selected = new PendingCallSynchronization();
                        required.Add(instruction.Offset, selected);
                    }
                    selected.Locals.UnionWith(before);
                    selected.Reloads.UnionWith(synchronization.Reloads);
                }
                dirty.ExceptWith(synchronization.Locals);
            }

            if (outputs.TryGetValue(blockId, out var previous) &&
                previous.SetEquals(dirty))
            {
                continue;
            }
            outputs[blockId] = dirty;
            foreach (var successor in block.Exit.GetSuccessors())
            {
                if (!method.Blocks.ContainsKey(successor))
                {
                    continue;
                }
                if (!inputs.TryGetValue(successor, out var input))
                {
                    input = [];
                    inputs.Add(successor, input);
                }
                var previousCount = input.Count;
                input.UnionWith(dirty);
                var changed = input.Count != previousCount;
                if ((changed || !outputs.ContainsKey(successor)) &&
                    queued.Add(successor))
                {
                    pending.Enqueue(successor);
                }
            }
        }

        return required.ToImmutableDictionary(
            pair => pair.Key,
            pair => new AddressTakenAggregateCallSynchronization(
                pair.Value.Locals.Order().ToImmutableArray(),
                pair.Value.Reloads.Order().ToImmutableArray()));
    }
}
