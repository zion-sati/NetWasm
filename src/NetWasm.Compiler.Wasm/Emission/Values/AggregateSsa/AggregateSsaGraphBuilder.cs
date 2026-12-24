// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

internal sealed class AggregateSsaGraphBuilder : IAggregateSsaGraphBuilder
{
    public AggregateSsaGraph Build(StructuredMethod method)
    {
        var blocks = ReachableBlocks(method);
        var blockByInstruction = blocks.Values
            .SelectMany(block => block.Instructions.Select(instruction => (instruction.Offset, block.Id)))
            .ToImmutableDictionary(pair => pair.Offset, pair => pair.Id);
        var successors = blocks.ToImmutableDictionary(
            pair => pair.Key,
            pair => pair.Value.Exit.GetSuccessors().Where(blocks.ContainsKey).Distinct().ToImmutableArray());
        var predecessors = blocks.Keys.ToDictionary(
            block => block,
            _ => ImmutableArray.CreateBuilder<StructuredBlockId>());
        foreach ((var block, var targets) in successors)
        {
            foreach (var target in targets)
            {
                predecessors[target].Add(block);
            }
        }
        return new(method.EntryBlock, blocks, blockByInstruction, successors,
            predecessors.ToImmutableDictionary(pair => pair.Key, pair => pair.Value.ToImmutable()));
    }

    private static ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition> ReachableBlocks(StructuredMethod method)
    {
        var reachable = ImmutableDictionary.CreateBuilder<StructuredBlockId, StructuredBlockDefinition>();
        var pending = new System.Collections.Generic.Queue<StructuredBlockId>();
        pending.Enqueue(method.EntryBlock);
        while (pending.TryDequeue(out var id))
        {
            if (!method.Blocks.TryGetValue(id, out var block) || reachable.ContainsKey(id))
            {
                continue;
            }
            reachable.Add(id, block);
            foreach (var successor in block.Exit.GetSuccessors())
            {
                pending.Enqueue(successor);
            }
        }
        return reachable.ToImmutable();
    }
}
