// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

// A forward pass over the blocks of the run: which locals may not be stored yet, all of them where it is entered. A local
// read while it may not be is shared, as is one whose address is taken.
internal sealed class PathLocalFinder : IPathLocalFinder
{
    public ImmutableArray<int> Find(ControlFlowGraph graph, int join, int end)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var instructions = graph.MethodBody.Instructions;
        var starts = graph.Blocks.ToDictionary(static block => block.Index, block => CilInstructionIndex.Of(instructions, block.Instructions[0]));
        var candidates = Candidates(graph.MethodBody, join, end);
        var shared = new HashSet<int>();
        var entries = new Dictionary<int, ImmutableHashSet<int>>();
        var pending = new SortedSet<int>();
        foreach (var block in starts.Keys.Where(InRun))
        {
            if (starts[block] == join || graph.Predecessors[block].Concat(graph.ExceptionalPredecessors[block]).Any(from => !InRun(from))) Enter(block, candidates);
        }
        while (pending.Count > 0)
        {
            var block = pending.Min;
            pending.Remove(block);
            var left = Walk(block);
            foreach (var next in graph.Successors[block]) Enter(next, left);
            // What is not stored where a region starts may not be anywhere in it.
            foreach (var region in graph.MethodBody.ExceptionRegions.Where(region => graph.GetBlockAtOffset(region.TryOffset).Index == block))
            {
                Enter(graph.GetBlockAtOffset(region.HandlerOffset).Index, entries[block]);
                if (region.FilterOffset is { } filter) Enter(graph.GetBlockAtOffset(filter).Index, entries[block]);
            }
        }
        return [.. candidates.Except(shared).Order()];

        bool InRun(int block) => starts[block] >= join && starts[block] < end;

        void Enter(int block, ImmutableHashSet<int> missing)
        {
            if (!InRun(block)) return;
            var known = entries.GetValueOrDefault(block);
            var merged = (known ?? []).Union(missing);
            if (known is not null && merged.Count == known.Count) return;
            entries[block] = merged;
            pending.Add(block);
        }

        ImmutableHashSet<int> Walk(int block)
        {
            var missing = entries[block];
            foreach (var instruction in graph.GetBlock(block).Instructions.Take(end - starts[block]))
            {
                if (instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index stored }) missing = missing.Remove(stored.Value);
                if (instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index loaded } && missing.Contains(loaded.Value)) shared.Add(loaded.Value);
            }
            return missing;
        }
    }

    private static bool IsLocalAccess(CilInstruction instruction) =>
        instruction.Operation is CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress;

    private static ImmutableHashSet<int> Candidates(CilMethodBody body, int join, int end)
    {
        var accesses = body.Instructions.Select(static (instruction, index) => (instruction, index)).Where(static pair => IsLocalAccess(pair.instruction)).ToArray();
        return
        [
            .. accesses.Select(static access => ((CilOperand.Index)access.instruction.Operand).Value)
                .Except(accesses.Where(access => access.index < join || access.index >= end || access.instruction.Operation == CilOperation.LoadLocalAddress)
                    .Select(static access => ((CilOperand.Index)access.instruction.Operand).Value))
                .Except(body.PinnedLocals),
        ];
    }
}
