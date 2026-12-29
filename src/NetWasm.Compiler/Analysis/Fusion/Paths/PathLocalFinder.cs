// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

// A forward pass over the method: which locals may hold what the other side of the run's edge stored, or nothing yet. All of
// them may where the run is entered and where it is left. A local read while it may is shared, as is one whose address is taken.
// Each block of a try may go to its handlers, one that raises nothing by a leave, or in an inner handler on the way to an outer one.
internal sealed class PathLocalFinder : IPathLocalFinder
{
    public ImmutableArray<int> Find(ControlFlowGraph graph, int join, int end)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var instructions = graph.MethodBody.Instructions;
        var starts = graph.Blocks.ToDictionary(static block => block.Index, block => CilInstructionIndex.Of(instructions, block.Instructions[0]));
        var candidates = Candidates(graph.MethodBody, join, end);
        var handlers = graph.MethodBody.ExceptionRegions
            .SelectMany(region => graph.Blocks.Where(block => block.StartOffset < region.TryOffset + region.TryLength && block.Instructions[^1].Offset >= region.TryOffset)
                .SelectMany(block => new[] { region.FilterOffset ?? region.HandlerOffset, region.HandlerOffset }.Select(entry => (block.Index, Handler: graph.GetBlockAtOffset(entry).Index))))
            .ToLookup(static pair => pair.Index, static pair => pair.Handler);
        var shared = new HashSet<int>();
        var entries = new Dictionary<int, ImmutableHashSet<int>>();
        var pending = new SortedSet<int>();
        // Each block is looked at, also one whose locals all have this side's values: the run may end within it.
        foreach (var block in graph.Blocks) Enter(block.Index, []);
        foreach (var (from, to) in graph.Blocks.SelectMany(block => Ways(block.Index).Concat(handlers[block.Index]).Select(next => (block.Index, next))))
        {
            if (Ends(from) != Starts(to)) Enter(to, candidates);
        }
        while (pending.Count > 0)
        {
            var block = pending.Min;
            pending.Remove(block);
            var left = Walk(block);
            foreach (var next in Ways(block)) Enter(next, left);
            // What a block starts with, its handlers may still find, and where the run ends in it what either side stored.
            foreach (var next in handlers[block]) Enter(next, Starts(block) == Ends(block) ? entries[block] : candidates);
        }
        return [.. candidates.Except(shared).Order()];

        IEnumerable<int> Ways(int block) => graph.Successors[block].Concat(graph.FinallySuccessors[block]);

        bool Starts(int block) => InRun(starts[block]);

        bool Ends(int block) => InRun(starts[block] + graph.Blocks[block].Instructions.Length - 1);

        bool InRun(int index) => index >= join && index < end;

        void Enter(int block, ImmutableHashSet<int> others)
        {
            var known = entries.GetValueOrDefault(block);
            var merged = (known ?? []).Union(others);
            if (known is not null && merged.Count == known.Count) return;
            entries[block] = merged;
            pending.Add(block);
        }

        ImmutableHashSet<int> Walk(int block)
        {
            var others = entries[block];
            var index = starts[block];
            foreach (var instruction in graph.GetBlock(block).Instructions)
            {
                if (index > starts[block] && InRun(index) != InRun(index - 1)) others = candidates;
                if (instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index stored }) others = others.Remove(stored.Value);
                if (instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index loaded } && others.Contains(loaded.Value)) shared.Add(loaded.Value);
                index++;
            }
            return others;
        }
    }

    private static bool IsLocalAccess(CilInstruction instruction) =>
        instruction.Operation is CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress;

    private static ImmutableHashSet<int> Candidates(CilMethodBody body, int join, int end) =>
    [
        .. body.Instructions.Take(end).Skip(join).Where(IsLocalAccess).Select(Local)
            .Except(body.Instructions.Where(static instruction => instruction.Operation == CilOperation.LoadLocalAddress).Select(Local))
            // A filter runs before the finallys inside its try, which no edge says.
            .Except(body.Instructions.Where(instruction => instruction.Operation == CilOperation.StoreLocal &&
                body.ExceptionRegions.Any(region => instruction.Offset >= region.FilterOffset && instruction.Offset < region.HandlerOffset)).Select(Local))
            .Except(body.PinnedLocals),
    ];

    private static int Local(CilInstruction instruction) => ((CilOperand.Index)instruction.Operand).Value;
}
