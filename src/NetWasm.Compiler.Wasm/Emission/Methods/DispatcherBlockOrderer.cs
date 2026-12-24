// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// The order the cases of a dispatcher's branch table take. Blocks whose transitions form no cycle are laid out so that every
// block comes after the blocks it transitions to, largest target first among those ready, which lets each transition be a
// forward branch to a case below it. With a cycle the blocks are laid out in reverse.
internal sealed class DispatcherBlockOrderer : IDispatcherBlockOrderer
{
    public DispatcherBlockOrder Order(ImmutableArray<StructuredDispatcherBlock> blocks)
    {
        var byTarget = blocks.ToDictionary(
            block => block.Occurrence.Block.Value);
        var predecessors = blocks.ToDictionary(
            block => block.Occurrence.Block.Value,
            _ => new List<int>());
        var outgoing = blocks.ToDictionary(
            block => block.Occurrence.Block.Value,
            block => Successors(block).Count(byTarget.ContainsKey));
        foreach (var block in blocks)
        {
            var source = block.Occurrence.Block.Value;
            foreach (var successor in Successors(block).Where(byTarget.ContainsKey))
            {
                predecessors[successor].Add(source);
            }
        }

        var ready = new SortedSet<int>(outgoing
            .Where(pair => pair.Value == 0)
            .Select(pair => pair.Key));
        var ordered = ImmutableArray.CreateBuilder<StructuredDispatcherBlock>(
            blocks.Length);
        while (ready.Count != 0)
        {
            var target = ready.Max;
            ready.Remove(target);
            ordered.Add(byTarget[target]);
            foreach (var predecessor in predecessors[target])
            {
                if (--outgoing[predecessor] == 0)
                {
                    ready.Add(predecessor);
                }
            }
        }

        var isAcyclic = ordered.Count == blocks.Length;
        return new DispatcherBlockOrder(isAcyclic ? ordered.ToImmutable() : [.. blocks.Reverse()], isAcyclic);
    }

    private static IEnumerable<int> Successors(StructuredDispatcherBlock block)
    {
        if (block.WhenTrue is { } whenTrue)
        {
            yield return whenTrue.Value;
        }
        if (block.WhenFalse is { } whenFalse)
        {
            yield return whenFalse.Value;
        }
    }
}
